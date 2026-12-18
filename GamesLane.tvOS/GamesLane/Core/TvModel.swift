import Foundation
import Observation

/// The TV app's state (see "Apple TV app" in the developer guide): registers the TV, connects to the hub, keeps the
/// TV's status (`TvConnect`, `TvUpdated`) and follows the session of the user whose games it shows, as an observer.
@MainActor
@Observable
final class TvModel {
    /// What the screen shows.
    enum Screen: Equatable {
        case connecting, pairing, waiting, lobby, game
    }

    /// A banner on screen; `id` tells one from the next.
    struct ShownBanner: Equatable {
        let id: Int
        let banner: Banner
    }

    /// Spit's and Speed's countdown on screen: from 3 seconds at `started`, then its word from `finished`.
    struct Countdown: Equatable {
        static let seconds = 3

        let id: Int
        let word: String
        let started: Date
        var finished: Date?
    }

    let server: URL
    private(set) var status: TvStatus?
    private(set) var texts = Texts(code: Texts.deviceLanguage())
    private(set) var state: SessionState?
    private(set) var game: TvGame?
    private(set) var connected = false
    /// Changes each time a success is celebrated (confetti), and each time the cards are shuffled.
    private(set) var celebration = 0
    private(set) var shuffle = 0
    private(set) var banner: ShownBanner?
    private(set) var countdown: Countdown?

    @ObservationIgnored private var hub: HubConnection!
    @ObservationIgnored private var token: String?
    @ObservationIgnored private var session: String?
    @ObservationIgnored private var notices = GameNotices()
    @ObservationIgnored private var shown = 0
    @ObservationIgnored private var codeRefresh: Task<Void, Never>?
    @ObservationIgnored private var translations: [String: [String: String]] = [:]

    init(server: URL = ServerAddress.current) {
        self.server = server
        hub = HubConnection(url: ServerAddress.hubURL(server)) { [weak self] in self?.token }
        hub.onConnected = { [weak self] in self?.hubConnected() }
        hub.onDisconnected = { [weak self] in self?.connected = false }
        hub.onUnauthorized = { [weak self] in self?.tokenRefused() }
        hub.on("TvUpdated") { [weak self] arguments in
            guard let value = arguments.first, let status = try? SignalRProtocol.decode(TvStatus.self, from: value) else {
                return
            }
            self?.apply(status)
        }
        hub.on("StateUpdated") { [weak self] arguments in
            if let value = arguments.first {
                self?.receive(value)
            }
        }
    }

    var screen: Screen {
        guard let status else {
            return .connecting
        }
        guard let viewer = status.viewer else {
            return .pairing
        }
        guard viewer.sessionId != nil, let state else {
            return .waiting
        }
        if state.inLobby {
            return .lobby
        }
        return game == nil ? .waiting : .game
    }

    /// Registers the TV if it has no token yet (trying again every 5 seconds), then connects.
    func start() async {
        token = TvAccount.load(for: server)
        while token == nil {
            token = try? await TvAccount.register(with: server)
            if token == nil {
                try? await Task.sleep(for: .seconds(5))
            }
        }
        hub.start()
    }

    private func tokenRefused() {
        TvAccount.forget(server)
        token = nil
        status = nil
        Task { await start() }
    }

    private func hubConnected() {
        connected = true
        // The server forgot which session the TV watched: it enters it again once it knows the TV's status.
        session = nil
        Task { await tvConnect() }
    }

    private func tvConnect() async {
        guard let value = try? await hub.invoke("TvConnect"), let status = try? SignalRProtocol.decode(TvStatus.self, from: value) else {
            return
        }
        apply(status)
    }

    private func apply(_ status: TvStatus) {
        self.status = status
        codeRefresh?.cancel()
        codeRefresh = Task { [weak self] in
            try? await Task.sleep(for: .seconds(max(status.codeExpiresAt.timeIntervalSinceNow, 1)))
            guard !Task.isCancelled else {
                return
            }
            await self?.tvConnect()
        }
        Task { await useLanguage(status.viewer?.language ?? Texts.deviceLanguage()) }
        Task { await follow(status.viewer?.sessionId) }
    }

    /// The texts in `code`, from the server (once per language).
    private func useLanguage(_ code: String) async {
        let code = Texts.codes.contains(code) ? code : "en"
        guard code != texts.code || translations[code] == nil else {
            return
        }
        if code != "en", translations[code] == nil,
           let answer = try? await URLSession.shared.data(from: server.appendingPathComponent("api/tv/texts/\(code)")),
           (answer.1 as? HTTPURLResponse)?.statusCode == 200 {
            translations[code] = try? JSONDecoder().decode([String: String].self, from: answer.0)
        }
        texts = Texts(code: code, table: translations[code] ?? [:])
    }

    /// Watches `sessionId` (the session the user has open), leaving the one watched before.
    private func follow(_ sessionId: String?) async {
        guard sessionId != session else {
            return
        }
        let old = session
        session = sessionId
        if state?.sessionId != sessionId {
            state = nil
            game = nil
            notices.reset()
            countdown = nil
        }
        if let old {
            _ = try? await hub.invoke("LeaveSession", old)
        }
        guard let sessionId, session == sessionId else {
            return
        }
        do {
            let entry = try await hub.invoke("EnterSession", sessionId) as? [String: Any]
            if let value = entry?["state"] {
                receive(value)
            }
        } catch {
            // No such game (any more): the waiting screen shows until the user opens another.
            if session == sessionId {
                state = nil
                game = nil
            }
        }
    }

    /// A new public state of the session watched.
    private func receive(_ value: Any) {
        guard let data = try? JSONSerialization.data(withJSONObject: value),
              let state = try? JSONDecoder.gamesLane.decode(SessionState.self, from: data),
              state.sessionId == session else {
            return
        }
        self.state = state
        if state.inLobby {
            game = nil
            notices.lobby()
            return
        }
        game = TvGame.decode(state.gameType, from: data)
        if let game {
            notices.notice(game, state, texts).forEach(apply)
        }
    }

    private func apply(_ effect: GameEffect) {
        let sounds = GameSounds.shared
        switch effect {
        case .sound(let sound, let delay):
            sounds.play(sound, after: delay)
        case .shuffle:
            shuffle += 1
            sounds.play(.shuffle)
        case .celebrate:
            celebration += 1
            sounds.play(.victory)
        case .banner(let banner, let sound, let delay):
            Task {
                try? await Task.sleep(for: .seconds(delay))
                show(banner, sound)
            }
        case .countdown(let word):
            startCountdown(word)
        case .countdownEnd:
            if let id = countdown?.id {
                finishCountdown(id)
            }
        case .countdownStop:
            countdown = nil
        }
    }

    private func show(_ banner: Banner, _ sound: GameSounds.Sound?) {
        if let sound {
            GameSounds.shared.play(sound)
        }
        shown += 1
        let id = shown
        self.banner = ShownBanner(id: id, banner: banner)
        Task {
            try? await Task.sleep(for: .seconds(banner.duration))
            if self.banner?.id == id {
                self.banner = nil
            }
        }
    }

    /// Spit's and Speed's countdown: a beep each second, a whole tone higher each time, then its word with a burst
    /// (`startCountdown` in race.js).
    private func startCountdown(_ word: String) {
        shown += 1
        let id = shown
        countdown = Countdown(id: id, word: word, started: Date())
        GameSounds.shared.play(.beep(0))
        Task {
            for step in 1...Countdown.seconds {
                try? await Task.sleep(for: .seconds(1))
                guard countdown?.id == id, countdown?.finished == nil else {
                    return
                }
                if step < Countdown.seconds {
                    GameSounds.shared.play(.beep(step))
                } else {
                    finishCountdown(id)
                }
            }
        }
    }

    private func finishCountdown(_ id: Int) {
        guard countdown?.id == id, countdown?.finished == nil else {
            return
        }
        countdown?.finished = Date()
        GameSounds.shared.play(.burst)
        Task {
            try? await Task.sleep(for: .seconds(0.8))
            if countdown?.id == id {
                countdown = nil
            }
        }
    }
}

