import CoreImage.CIFilterBuiltins
import SwiftUI

/// A QR code of `text` (Core Image's generator), drawn sharp at any size on a white square, `margin` from its edges.
struct QRCodeView: View {
    let text: String
    var margin: CGFloat = 16

    var body: some View {
        if let image = Self.image(text) {
            Image(decorative: image, scale: 1)
                .interpolation(.none)
                .resizable()
                .scaledToFit()
                .padding(margin)
                .background(.white, in: RoundedRectangle(cornerRadius: margin))
        }
    }

    static func image(_ text: String) -> CGImage? {
        let filter = CIFilter.qrCodeGenerator()
        filter.message = Data(text.utf8)
        filter.correctionLevel = "M"
        guard let output = filter.outputImage else {
            return nil
        }
        return CIContext().createCGImage(output, from: output.extent)
    }
}

/// A private game's code at the end of a game's top bar (`.tv-code-qr` and `.code` in styles.css): the QR code of its
/// invite link on white, a key, and the code in gold. Nothing for a public game, which cannot be joined by its code.
struct SessionCodeView: View {
    let state: SessionState
    let server: URL
    var size: CGFloat = 205
    /// The code's text size, kept apart from the QR code's `size`.
    var textSize: CGFloat = 128

    var body: some View {
        if !state.isPublic {
            HStack(spacing: 26) {
                QRCodeView(text: ServerAddress.joinURL(server, code: state.sessionId).absoluteString, margin: 10)
                    .frame(width: size, height: size)
                Text("🔑")
                    .font(.system(size: textSize))
                    .accessibilityHidden(true)
                Text(state.sessionId)
                    .font(.system(size: textSize, weight: .bold))
                    .kerning(0.12 * textSize)
                    .foregroundStyle(Theme.gold)
                    .lineLimit(1)
                    .fixedSize()
                    .environment(\.layoutDirection, .leftToRight)
            }
            .layoutPriority(1)
        }
    }
}

/// A private game's code in its lobby, large: the QR code of its invite link, the code, and how to join with them.
/// Nothing for a public game.
struct SessionInviteView: View {
    let state: SessionState
    let texts: Texts
    let server: URL

    var body: some View {
        if !state.isPublic {
            VStack(spacing: 20) {
                QRCodeView(text: ServerAddress.joinURL(server, code: state.sessionId).absoluteString)
                    .frame(width: 360, height: 360)
                Text(state.sessionId)
                    .font(.system(size: 88, weight: .heavy, design: .monospaced))
                    .kerning(12)
                    .foregroundStyle(Theme.primaryDark)
                    .environment(\.layoutDirection, .leftToRight)
                Text(texts.t("Scan the QR code to join, or enter the code on the GamesLane main screen"))
                    .font(.system(size: 41))
                    .multilineTextAlignment(.center)
                    .frame(width: 440)
                    .fixedSize(horizontal: false, vertical: true)
            }
            .padding(40)
            .frame(width: 560)
            .background(Theme.surfaceSoft, in: RoundedRectangle(cornerRadius: 28))
        }
    }
}
