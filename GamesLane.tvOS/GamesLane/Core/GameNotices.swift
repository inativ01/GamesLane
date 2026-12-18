import Foundation

/// A banner across the screen for a moment (`showBanner` in common.js): gold, Final Card's green protection and orange
/// alarm, or a small one near the top.
struct Banner: Equatable {
    enum Kind {
        case gold, protect, caught, small
    }

    let title: String
    var text = ""
    let kind: Kind

    var duration: Double { kind == .small ? 2.2 : 2.8 }
}

/// What the TV plays and shows for a change in a game.
enum GameEffect: Equatable {
    case sound(GameSounds.Sound, after: Double = 0)
    /// The cards shuffled, with their sound.
    case shuffle
    /// Confetti with the victory tune.
    case celebrate
    case banner(Banner, sound: GameSounds.Sound?, after: Double = 0)
    /// Spit's or Speed's countdown starts (with `word` at its end), ends with the cards turned up, or stops.
    case countdown(word: String)
    case countdownEnd
    case countdownStop
}

/// The sounds, confetti and banners for what changed in a game since the last update, as each game's page plays them
/// for everyone, observers too (see "Game sounds and animations" in the developer guide). The game's moments (see
/// "Celebrations and results") show their banners one after the other, each once, as they come, with the sound everyone
/// hears, if any; a result celebrates once, as the page does for a watcher on a TV.
struct GameNotices {
    /// How long a moment's banner shows before the next one.
    static let momentSpacing = 2.3

    private var tracker = ChangeTracker()
    private var seenMoments = Set<String>()
    private var momentsPrimed = false
    private var celebratedResult: String?
    private var before: TvGame?
    private var boardGameKey: String?
    private var chipsKey = ""
    private var countdownKey: String?
    private var countdownDone = false

    /// The session is in its lobby: the next game's first update counts as changed.
    mutating func lobby() {
        tracker.lobby()
        before = nil
        seenMoments.removeAll()
        momentsPrimed = true
    }

    /// Another session: as if the TV had just opened it.
    mutating func reset() {
        tracker.reset()
        before = nil
        boardGameKey = nil
        seenMoments.removeAll()
        momentsPrimed = false
        celebratedResult = nil
    }

    mutating func notice(_ game: TvGame, _ state: SessionState, _ texts: Texts) -> [GameEffect] {
        var effects: [GameEffect] = []
        let previous = before
        before = game
        defer { tracker.rendered() }
        func shuffles(_ count: Int) {
            if tracker.changed("shuffles", "\(state.gameNumber):\(count)") {
                effects.append(.shuffle)
            }
        }
        func changed(_ name: String, _ value: String) -> Bool {
            tracker.changed(name, value)
        }
        // Spit's and Speed's countdown, once both players have called.
        func countdown(_ phase: String, _ countdowns: Int, word: String) {
            let key = "\(state.gameNumber):\(countdowns)"
            if phase == "Countdown" {
                if countdownKey != key {
                    countdownKey = key
                    countdownDone = false
                    effects.append(.countdown(word: word))
                }
            } else if countdownKey != nil && !countdownDone {
                effects.append(countdownKey == key ? .countdownEnd : .countdownStop)
                countdownDone = true
            }
        }
        // A board game's piece set down or seeds sown, as on the page (not when a new game is laid out).
        func moved(_ board: String, round: Int = 1, sound: GameSounds.Sound = .checker) {
            let gameKey = "\(state.gameNumber):\(round)"
            if changed("board", "\(gameKey):\(board)") && boardGameKey == gameKey {
                effects.append(.sound(sound))
            }
            boardGameKey = gameKey
        }
        switch game {
        case .wolfAndSheep(let game):
            moved("\(game.board)", round: game.round)
        case .nineMensMorris(let game):
            moved("\(game.board)", round: game.round)
        case .mancala(let game):
            moved("\(game.bowls)", sound: .seeds)
        case .ticTacToe(let game):
            if changed("board", "\(game.round):\(game.board)"), case .ticTacToe(let old) = previous, old.round == game.round,
               zip(old.board, game.board).contains(where: { $0 == "None" && $1 != "None" }) {
                effects.append(.sound(.checker))
            }
        case .pokerHeist(let game):
            shuffles(game.shuffles)
            let key = "\(game.heist):\(game.stage)"
            let chips = game.stage < game.chips.count ? game.chips[game.stage] : []
            if changed("chips", "\(key):\(chips)") && chipsKey == key {
                effects.append(.sound(.chip))
            }
            chipsKey = key
            if changed("community", "\(game.heist):\(game.communityCards.count)") && !game.communityCards.isEmpty {
                effects.append(.sound(.card))
            }
            if changed("revealed", "\(game.heist):\(game.revealed.count)") && !game.revealed.isEmpty {
                effects.append(.sound(.card))
            }
        case .backgammon(let game):
            if changed("rolls", "\(game.gameNumber):\(game.rolls)") {
                effects.append(.sound(.dice))
            }
            let arrival = BackgammonBoard.arrivalKey(game)
            if changed("arrival", arrival) && !arrival.isEmpty {
                effects.append(.sound(.checker))
            }
        case .richManPoorMan(let game):
            shuffles(game.shuffles)
            if changed("throws", "\(game.gameNumber):\(game.throws)") && (game.currentThrow ?? game.lastThrow) != nil && game.phase == "Playing" {
                effects.append(.sound(.card))
            }
        case .fiveDice(let game):
            if changed("rolls", "\(game.rolls)"), case .fiveDice(let old) = previous, game.rolls > old.rolls {
                effects.append(.sound(.dice))
            }
            if changed("score", "\(game.round):\(String(describing: game.lastTurn?.seat)):\(game.lastTurn?.category ?? "")") && game.lastTurn != nil {
                effects.append(.sound(.chip))
            }
        case .finalCard(let game):
            shuffles(game.shuffles)
            if changed("actions", "\(state.gameNumber):\(game.actions)") {
                if game.events.contains(where: { $0.kind == "Played" || ($0.kind == "Drew" && $0.count > 0) }) {
                    effects.append(.sound(.card))
                }
                let finalCard = FinalCardTexts(game: game, state: state, texts: texts)
                let called = game.events.first { $0.kind == "CalledFinalCard" }
                if let called {
                    effects.append(.banner(Banner(title: "🛡 " + texts.t("Final Card!"), text: texts.t("{name} is protected", ["name": finalCard.name(called.seat)]),
                                                  kind: .protect), sound: .protect))
                }
                let caught = game.events.filter { $0.kind == "Caught" }
                if !caught.isEmpty {
                    let text = FinalCardTexts.parts(caught.map(finalCard.eventText).sentences).map(\.text).joined()
                    effects.append(.banner(Banner(title: "🚨 " + texts.t("Caught!"), text: text, kind: .caught), sound: .caught, after: called == nil ? 0 : 1.8))
                }
            }
        case .yaniv(let game):
            shuffles(game.shuffles)
            let yaniv = YanivTexts(game: game, state: state, texts: texts)
            if changed("turn", "\(state.gameNumber):\(game.roundNumber):\(String(describing: game.lastTurn))"), let turn = game.lastTurn,
               !turn.skipped && !turn.passed {
                effects.append(.sound(.card))
            }
            if changed("caller", "\(state.gameNumber):\(game.roundNumber):\(String(describing: game.caller))") && game.caller != nil {
                effects.append(.banner(Banner(title: texts.t("Yaniv!"), text: yaniv.callText, kind: .gold), sound: .yaniv))
            }
        case .hearts(let game):
            shuffles(game.shuffles)
            if changed("trick", "\(game.handNumber):\(game.shownTrick.cards)") && !game.shownTrick.cards.isEmpty {
                effects.append(.sound(.card))
            }
            let hand = "\(state.gameNumber):\(game.handNumber)"
            let broke = changed("broken", "\(hand):\(game.heartsBroken)") && game.heartsBroken
            if broke {
                effects.append(.sound(.glass))
            }
            if changed("queen", "\(hand):\(game.queenPlayed)") && game.queenPlayed {
                effects.append(.sound(.doom, after: broke ? 0.7 : 0))
            }
        case .spades(let game):
            shuffles(game.shuffles)
            if changed("trick", "\(game.handNumber):\(game.shownTrick.cards)") && !game.shownTrick.cards.isEmpty {
                effects.append(.sound(.card))
            }
            if changed("broken", "\(state.gameNumber):\(game.handNumber):\(game.spadesBroken)") && game.spadesBroken {
                effects.append(.sound(.glass))
            }
        case .dominoes(let game):
            if changed("action", "\(state.gameNumber):\(game.roundNumber):\(game.actions)"), let action = game.lastAction,
               action.kind == "Played" || action.kind == "Drew" {
                effects.append(.sound(.checker))
            }
        case .rummy(let game):
            if changed("action", "\(state.gameNumber):\(game.roundNumber):\(game.actions)") && game.phase == "Playing" {
                effects.append(.sound(.card))
            }
            let roundWon = game.phase == "RoundOver" && game.lastResult?.winnerSeat != nil
        case .spit(let game):
            shuffles(game.shuffles)
            if changed("actions", "\(state.gameNumber):\(game.actions)") && game.actions > 0 {
                effects.append(.sound(.card))
            }
            countdown(game.phase, game.countdowns, word: SpitTexts(game: game, state: state, texts: texts).callWord)
        case .speed(let game):
            shuffles(game.shuffles)
            if changed("actions", "\(state.gameNumber):\(game.actions)") && game.actions > 0 {
                effects.append(.sound(.card))
            }
            countdown(game.phase, game.countdowns, word: SpeedTexts(game: game, state: state, texts: texts).callWord)
        case .canasta(let game):
            if changed("action", "\(state.gameNumber):\(game.roundNumber):\(game.actions)") && game.actions > 0 {
                effects.append(.sound(.card))
            }
        }
        effects += result(state)
        effects += moments(state, texts)
        return effects
    }

    /// The banners of the moments that came since the last update (none when the TV opens a game being played), one
    /// after the other, with the sound everyone hears, if any.
    private mutating func moments(_ state: SessionState, _ texts: Texts) -> [GameEffect] {
        let fresh = (state.moments ?? []).filter { seenMoments.insert("\(state.gameNumber):\($0.key)").inserted }
        defer { momentsPrimed = true }
        guard momentsPrimed else {
            return []
        }
        return fresh.enumerated().map { i, moment in
            var values: [String: Any] = moment.values
            values["name"] = state.names(moment.seats, texts)
            let sound: GameSounds.Sound? = switch moment.everyone {
            case "Fanfare": .fanfare
            case "OhOh": .ohoh
            default: nil
            }
            return .banner(Banner(title: texts.t(moment.text, values), kind: .small), sound: sound, after: Double(i) * Self.momentSpacing)
        }
    }

    /// The result's celebration, once (not when the TV opens a finished game): the confetti and the victory tune for the
    /// winners or the crew, the defeat tune for the crew's failure, nothing for a draw.
    private mutating func result(_ state: SessionState) -> [GameEffect] {
        guard let result = state.result else {
            return []
        }
        let key = "\(state.sessionId):\(state.gameNumber):\(result)"
        guard celebratedResult != key else {
            return []
        }
        let opening = celebratedResult == nil && !momentsPrimed
        celebratedResult = key
        if opening || result.isDraw {
            return []
        }
        return result.crewWon == false ? [.sound(.defeat)] : [.celebrate]
    }
}
