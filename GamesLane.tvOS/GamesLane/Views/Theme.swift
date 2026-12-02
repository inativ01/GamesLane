import SwiftUI

/// The site's colors (`:root` in styles.css), taken from the GamesLane logo.
enum Theme {
    static let background = Color(hex: 0xF5F1EA)
    static let surface = Color.white
    static let surfaceSoft = Color(hex: 0xEFE7DB)
    static let ink = Color(hex: 0x1F1A15)
    static let muted = Color(hex: 0x6B6258)
    static let line = Color(hex: 0xE3D9CB)
    static let gold = Color(hex: 0xE6A93C)
    static let primary = Color(hex: 0xC2561A)
    static let primaryDark = Color(hex: 0x9F4413)
    static let red = Color(hex: 0xA8321F)
    static let green = Color(hex: 0x2F7D45)
}

extension Color {
    init(hex: UInt32, opacity: Double = 1) {
        self.init(.sRGB, red: Double((hex >> 16) & 0xFF) / 255, green: Double((hex >> 8) & 0xFF) / 255,
                  blue: Double(hex & 0xFF) / 255, opacity: opacity)
    }
}

/// A user's icon: an emoji, or a picture on the server (an address starting with `/`).
struct IconView: View {
    let icon: String?
    let server: URL
    var size: CGFloat = 40

    var body: some View {
        if let url = ServerAddress.iconURL(server, icon: icon) {
            AsyncImage(url: url) { image in
                image.resizable().scaledToFill()
            } placeholder: {
                Color.clear
            }
            .frame(width: size, height: size)
            .clipShape(Circle())
        } else {
            Text(icon ?? "")
                .font(.system(size: size * 0.85))
                .frame(width: size, height: size)
        }
    }
}

/// A seat's icon and name (only the icon when `iconOnly`, if it has one), with "(away)" and a spinner while its holder
/// is disconnected (see `seatLabel` in common.js).
struct SeatLabel: View {
    let seat: SeatInfo?
    let fallback: String
    let texts: Texts
    let server: URL
    var size: CGFloat = 34
    var iconOnly = false

    var body: some View {
        HStack(spacing: size * 0.3) {
            if let seat {
                IconView(icon: seat.icon, server: server, size: size)
            }
            if !iconOnly || seat == nil {
                Text(name)
                    .lineLimit(1)
            }
            if let seat, seat.status != "Present" {
                ProgressView()
                    .scaleEffect(0.6)
                    .frame(width: size * 0.7, height: size * 0.7)
            }
        }
    }

    private var name: String {
        guard let seat else {
            return fallback
        }
        return seat.status == "Away" ? "\(seat.name) \(texts.t("(away)"))" : seat.name
    }
}

/// A game's top line on the TV, for every game the TV shows: the game's picture and name, `content` (the game's own
/// facts), and at the end, in a private game, its code and the QR code to join it.
struct GameHeader<Content: View>: View {
    let state: SessionState
    let texts: Texts
    let server: URL
    @ViewBuilder let content: Content

    var body: some View {
        HStack(spacing: 24) {
            if let picture = Games.pictures[state.gameType] {
                Image("Games/\(picture)").resizable().scaledToFit().frame(width: 192, height: 192)
            }
            Text(texts.t(Games.names[state.gameType] ?? state.gameType))
                .font(.system(size: 130, weight: .heavy))
                .lineLimit(1)
                .minimumScaleFactor(0.3)
            content
            SessionCodeView(state: state, server: server)
        }
    }
}

/// The TV background picture (the app icon's background, without text) filling the screen, with `content` in the
/// middle and the GamesLane name filling most of the room above it (as the web TV app, tv.html).
struct SplashScreen<Content: View>: View {
    @ViewBuilder let content: Content

    var body: some View {
        ZStack {
            Image("Background")
                .resizable()
                .scaledToFill()
                .ignoresSafeArea()
            GeometryReader { geometry in
                VStack(spacing: 0) {
                    Image("Name")
                        .resizable()
                        .scaledToFit()
                        .shadow(color: .black.opacity(0.5), radius: 12, y: 4)
                        .accessibilityLabel("GamesLane")
                        .frame(maxWidth: 0.8 * geometry.size.width)
                        .padding(.vertical, 0.04 * geometry.size.height)
                        .frame(maxHeight: .infinity)
                    content
                    Color.clear.frame(maxHeight: .infinity)
                }
                .frame(width: geometry.size.width, height: geometry.size.height)
            }
        }
    }
}

/// A rounded, slightly see-through panel in the site's colors.
struct Panel<Content: View>: View {
    @ViewBuilder let content: Content

    var body: some View {
        content
            .padding(36)
            .background(Theme.background.opacity(0.94), in: RoundedRectangle(cornerRadius: 28))
            .foregroundStyle(Theme.ink)
            .shadow(color: .black.opacity(0.35), radius: 20, y: 8)
    }
}
