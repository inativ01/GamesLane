import SwiftUI

extension SessionState {
    /// The lobby's status line (see `lobbyStatus` in common.js, as an observer sees it), after the session's notice.
    func lobbyStatus(_ texts: Texts) -> String {
        let taken = seats.compactMap { $0 }.count
        let status: String
        if taken < minSeats {
            status = texts.t("Waiting for players ({taken}/{needed} needed)…", ["taken": taken, "needed": minSeats])
        } else if isPublic {
            let host = seats.compactMap { $0 }.first { $0.playerId == hostPlayerId }?.name ?? ""
            status = nextSeat != nil
                ? texts.t("Waiting for more players to join, or for {name} to start the game.", ["name": host])
                : texts.t("Waiting for {name} to start the game.", ["name": host])
        } else {
            status = texts.t("Ready to start.")
        }
        return [notice.map(texts.server), status].compactMap { $0 }.filter { !$0.isEmpty }.joined(separator: " ")
    }

    /// The next empty seat the chosen options allow, or nil.
    var nextSeat: Int? {
        seats.prefix(maxSeats).firstIndex { $0 == nil }
    }

    /// The seats shown in the lobby: in a private game with named seats, every seat the options allow; otherwise the
    /// taken ones and, in a private game, the next empty one while there is room (players join a public game from the
    /// main screen).
    var lobbySeats: [Int] {
        let next = isPublic ? nil : nextSeat
        let named = !isPublic && !(seatNames ?? []).isEmpty
        return seats.indices.filter { seats[$0] != nil || $0 == next || (named && $0 < maxSeats) }
    }

    /// The seat's title: its name with the chosen options (such as "North"), otherwise "Seat 2".
    func seatTitle(_ seat: Int, _ texts: Texts) -> String {
        if let names = seatNames, names.indices.contains(seat), !names[seat].isEmpty {
            return texts.t(names[seat])
        }
        return texts.t("Seat {n}", ["n": seat + 1])
    }
}

/// The session lobby: the game's picture and name, the seats (names and icons) and the lobby's status, and beside them,
/// in a private game, its code and the QR code to join it.
struct LobbyView: View {
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        ZStack {
            Theme.background.ignoresSafeArea()
            VStack(spacing: 36) {
                HStack(spacing: 32) {
                    if let picture = Games.pictures[state.gameType] {
                        Image("Games/\(picture)").resizable().scaledToFit().frame(width: 132, height: 132)
                    }
                    Text(texts.t(Games.names[state.gameType] ?? state.gameType))
                        .font(.system(size: 80, weight: .heavy))
                }
                HStack(alignment: .top, spacing: 40) {
                    players
                    SessionInviteView(state: state, texts: texts, server: server)
                }
            }
            .foregroundStyle(Theme.ink)
            .padding(60)
        }
        .ignoresSafeArea()
    }

    private var players: some View {
        VStack(alignment: .leading, spacing: 20) {
            HStack {
                Text(texts.t("Players")).font(.title2.bold())
                Spacer()
                Text("\(state.seats.compactMap { $0 }.count) / \(state.maxSeats)")
                    .font(.title2.monospacedDigit())
                    .foregroundStyle(Theme.muted)
            }
            Text(state.lobbyStatus(texts))
                .font(.title3)
                .foregroundStyle(Theme.primaryDark)
            LazyVGrid(columns: [GridItem(.adaptive(minimum: 380), spacing: 20)], alignment: .leading, spacing: 20) {
                ForEach(state.lobbySeats, id: \.self) { seat in
                    seatTile(seat)
                }
            }
        }
        .padding(40)
        .frame(maxWidth: 1400)
        .background(Theme.surfaceSoft, in: RoundedRectangle(cornerRadius: 28))
    }

    private func seatTile(_ seat: Int) -> some View {
        let info = state.seat(seat)
        return HStack(spacing: 16) {
            if let info {
                IconView(icon: info.icon, server: server, size: 54)
            } else {
                Color.clear.frame(width: 54, height: 54)
            }
            VStack(alignment: .leading, spacing: 2) {
                Text(info.map { $0.status == "Away" ? "\($0.name) \(texts.t("(away)"))" : $0.name } ?? texts.t("Empty seat"))
                    .lineLimit(1)
                    .font(.title3.weight(.semibold))
                    .foregroundStyle(info == nil ? Theme.muted : Theme.ink)
                Text(state.seatTitle(seat, texts))
                    .font(.callout)
                    .foregroundStyle(Theme.muted)
                    .lineLimit(1)
            }
        }
        .padding(.horizontal, 24)
        .padding(.vertical, 16)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Theme.surface, in: RoundedRectangle(cornerRadius: 18))
        .overlay(RoundedRectangle(cornerRadius: 18).stroke(Theme.line, lineWidth: 2))
    }
}
