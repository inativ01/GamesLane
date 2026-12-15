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
    static let statusInk = Color(hex: 0x4A4540)
    /// A score chip's background in the status bar (`--score-chip`).
    static let scoreChip = Color.white.opacity(0.55)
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

/// A game's top bar on the TV, for every game the TV shows, as the page's session bar on a TV (`.session-bar` in
/// styles.css): on a dark band across the screen, the game's picture and name, and at the end, in a private game, its
/// code and the QR code to join it.
struct GameHeader: View {
    static let height: CGFloat = 221

    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        HStack(spacing: 19) {
            if let picture = Games.pictures[state.gameType] {
                Image("Games/\(picture)").resizable().scaledToFit().frame(width: 205, height: 205)
                    .clipShape(RoundedRectangle(cornerRadius: 28))
                    .overlay(RoundedRectangle(cornerRadius: 28).strokeBorder(.white.opacity(0.15), lineWidth: 2))
            }
            Text(texts.t(Games.names[state.gameType] ?? state.gameType))
                .font(.system(size: 128, weight: .heavy))
                .lineLimit(1)
                .minimumScaleFactor(0.5)
                .frame(maxWidth: .infinity, alignment: .leading)
            SessionCodeView(state: state, server: server)
        }
        .foregroundStyle(.white)
        .padding(.horizontal, 24)
        .frame(height: Self.height)
        .frame(maxWidth: .infinity)
        .background(LinearGradient(colors: [Color(hex: 0x0D0C0B), Color(hex: 0x3A1A10)], startPoint: .topLeading, endPoint: .bottomTrailing))
    }
}

/// The page's status bar under the top bar (`.status-bar` in styles.css): `status` in the middle (and `extra`, when
/// there is one, at the end), and under them, when there is one, the score row (`.score-row`) after a faint line, on a
/// grey band across the screen.
enum StatusText {
    /// A status as the page's status bar shows it: without the 👉 and ⏳ that the bar's color stands for.
    static func clean(_ status: String) -> String {
        status.replacingOccurrences(of: "[👉⏳]\u{FE0F}?\\s*", with: "", options: .regularExpression)
            .trimmingCharacters(in: .whitespaces)
    }
}

struct StatusBar<Extra: View, Scores: View>: View {
    let status: Text
    @ViewBuilder let extra: Extra
    @ViewBuilder let scores: Scores

    var body: some View {
        VStack(spacing: 6) {
            HStack(spacing: 16) {
                if !(extra is EmptyView) {
                    Spacer(minLength: 0)
                }
                status
                    .font(.system(size: 32, weight: .bold))
                    .foregroundStyle(Theme.statusInk)
                    .multilineTextAlignment(.center)
                if !(extra is EmptyView) {
                    Spacer(minLength: 0)
                    extra
                }
            }
            .frame(minHeight: 45)
            if !(scores is EmptyView) {
                Rectangle().fill(.black.opacity(0.08)).frame(height: 2)
                HStack(spacing: 16) { scores }
            }
        }
        .padding(.horizontal, 24)
        .padding(.top, 8)
        .padding(.bottom, 6)
        .frame(maxWidth: .infinity)
        .background(LinearGradient(colors: [Color(hex: 0xE4E2DF), Color(hex: 0xD6D3CF)], startPoint: .top, endPoint: .bottom))
        .overlay(alignment: .bottom) { Rectangle().fill(Color(hex: 0xC4C0BA)).frame(height: 2) }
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
