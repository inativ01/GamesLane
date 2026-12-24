import SwiftUI

/// The screen for the TV's state: connecting, the pairing code, waiting for the user to open a game, the session lobby,
/// or the game; with the shuffle, Spit's and Speed's countdown, the banners and confetti on top.
struct RootView: View {
    let model: TvModel

    var body: some View {
        let texts = model.texts
        ZStack {
            screen(texts)
            if model.screen == .game, let state = model.state, let result = state.result {
                ResultsView(result: result, state: state, texts: texts, server: model.server)
            }
            ShuffleView(trigger: model.shuffle)
            if let countdown = model.countdown {
                CountdownView(countdown: countdown)
            }
            BannerView(shown: model.banner)
            ConfettiView(trigger: model.celebration)
            if model.status != nil && !model.connected {
                VStack {
                    Text(texts.t("Reconnecting…"))
                        .font(.headline)
                        .padding(.horizontal, 24)
                        .padding(.vertical, 10)
                        .background(.black.opacity(0.7), in: Capsule())
                        .foregroundStyle(.white)
                    Spacer()
                }
                .padding(.top, 20)
            }
        }
        .environment(\.layoutDirection, texts.isRightToLeft ? .rightToLeft : .leftToRight)
        .environment(\.locale, Locale(identifier: texts.code))
        .environment(\.cardLook, CardLook(model.status?.viewer))
        .onChange(of: model.screen, initial: true) { _, screen in
            // The screen saver stays away while a game or its lobby is on screen.
            UIApplication.shared.isIdleTimerDisabled = [TvModel.Screen.lobby, .game].contains(screen)
        }
    }

    /// The view of the TV's current screen.
    @ViewBuilder
    private func screen(_ texts: Texts) -> some View {
        switch model.screen {
        case .connecting:
            SplashScreen {
                Panel { Text(texts.t("Connecting…")).font(.title2) }
            }
        case .pairing:
            PairingView(status: model.status!, texts: texts, server: model.server)
        case .waiting:
            WaitingView(viewer: model.status!.viewer!, texts: texts, server: model.server)
        case .lobby:
            LobbyView(state: model.state!, texts: texts, server: model.server)
        case .game:
            GameView(game: model.game!, state: model.state!, texts: texts, server: model.server)
        }
    }
}

/// The game's screen, as its page shows it to observers.
struct GameView: View {
    let game: TvGame
    let state: SessionState
    let texts: Texts
    let server: URL
    @Environment(\.cardLook) private var look

    var body: some View {
        switch game {
        case .wolfAndSheep(let game): WolfAndSheepView(game: game, state: state, texts: texts, server: server)
        case .mancala(let game): MancalaView(game: game, state: state, texts: texts, server: server)
        case .nineMensMorris(let game): NineMensMorrisView(game: game, state: state, texts: texts, server: server)
        case .ticTacToe(let game): TicTacToeView(game: game, state: state, texts: texts, server: server)
        case .pokerHeist(let game): PokerHeistView(game: game, state: state, texts: texts, server: server)
        case .backgammon(let game): BackgammonView(game: game, state: state, texts: texts, server: server)
        case .richManPoorMan(let game): RichManPoorManView(game: game, state: state, texts: texts, server: server)
        case .fiveDice(let game): FiveDiceView(game: game, state: state, texts: texts, server: server)
        case .finalCard(let game): FinalCardView(game: game, state: state, texts: texts, server: server).environment(\.cardLook, CardLook())
        case .yaniv(let game): YanivView(game: game, state: state, texts: texts, server: server)
        case .hearts(let game): HeartsView(game: game, state: state, texts: texts, server: server)
        case .spades(let game): SpadesView(game: game, state: state, texts: texts, server: server)
        case .dominoes(let game): DominoesView(game: game, state: state, texts: texts, server: server)
        case .rummy(let game): RummyView(game: game.shown(tiles: look.tiles), state: state, texts: texts, server: server)
        case .spit(let game): SpitView(game: game, state: state, texts: texts, server: server)
        case .speed(let game): SpeedView(game: game, state: state, texts: texts, server: server)
        case .canasta(let game): CanastaView(game: game, state: state, texts: texts, server: server)
            .environment(\.cardLook, CardLook(classic: look.classic, twoColors: true))
        }
    }
}

/// Not linked: the TV background and the GamesLane name with the QR code of the site's address with the pairing code,
/// the code in large letters, and the users already paired with the TV.
struct PairingView: View {
    let status: TvStatus
    let texts: Texts
    let server: URL

    var body: some View {
        SplashScreen {
            Panel {
                HStack(spacing: 48) {
                    QRCodeView(text: ServerAddress.pairingURL(server, code: status.code).absoluteString)
                        .frame(width: 300, height: 300)
                    VStack(alignment: .leading, spacing: 18) {
                        Text(texts.t("Scan the QR code with your phone, or enter this code in your GamesLane profile"))
                            .font(.title3)
                            .fixedSize(horizontal: false, vertical: true)
                        Text(status.code)
                            .font(.system(size: 110, weight: .heavy, design: .monospaced))
                            .kerning(18)
                            .foregroundStyle(Theme.primaryDark)
                            .environment(\.layoutDirection, .leftToRight)
                        Text(server.host() ?? "")
                            .font(.headline)
                            .foregroundStyle(Theme.muted)
                        if !status.pairedWith.isEmpty {
                            Text(texts.t("Paired with {names}", ["names": status.pairedWith.joined(separator: ", ")]))
                                .font(.headline)
                                .foregroundStyle(Theme.muted)
                        }
                    }
                    .frame(maxWidth: 900, alignment: .leading)
                }
            }
        }
    }
}

/// Linked, no game open: the TV background with the user's icon and "Waiting for {name} to open a game…".
struct WaitingView: View {
    let viewer: TvViewer
    let texts: Texts
    let server: URL

    var body: some View {
        SplashScreen {
            Panel {
                HStack(spacing: 28) {
                    IconView(icon: viewer.icon, server: server, size: 90)
                    Text(texts.t("Waiting for {name} to open a game…", ["name": viewer.name]))
                        .font(.title2)
                }
            }
        }
    }
}
