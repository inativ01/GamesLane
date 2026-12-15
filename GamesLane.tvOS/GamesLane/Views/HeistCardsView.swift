import SwiftUI

/// The heist's challenge (red) and specialist (green) cards as observers see them (`body.observer main.poker-heist
/// .heist-cards` in styles.css), at the table's font size `f`: small cards lying on the table, slightly turned, each with
/// its picture, its kind and its name. Cards added for this heist are marked "New"; cards not used (yet) are faded.
struct HeistCardsView: View {
    let heist: PokerHeistTexts
    let f: CGFloat

    var body: some View {
        VStack(spacing: 0.5 * f) {
            ForEach(Array(heist.game.cards.enumerated()), id: \.element.key) { index, card in
                item(card)
                    .rotationEffect(.degrees(index.isMultiple(of: 2) ? -1 : 1))
            }
        }
        .padding(.top, 0.2 * f)
    }

    private func item(_ card: PokerHeistState.Card) -> some View {
        let texts = heist.texts
        let specialist = card.kind == "Specialist"
        let color = specialist ? Theme.green : Theme.red
        return HStack(spacing: 0.45 * f) {
            Image("PokerHeist/\(card.key)")
                .resizable()
                .scaledToFit()
                .padding(0.2 * f)
                .frame(width: 3 * f, height: 3 * f)
                .background(specialist ? Color(hex: 0xE6F3E9) : Color(hex: 0xFBE9E6), in: RoundedRectangle(cornerRadius: 16))
            VStack(alignment: .leading, spacing: 0.2 * f) {
                HStack(spacing: 0.3 * f) {
                    badge(texts.t(specialist ? "Specialist" : "Challenge"), background: color, ink: .white)
                    if heist.game.newCards.contains(card.key) {
                        badge(texts.t("New"), background: Theme.gold, ink: Color(hex: 0x0D0C0B))
                    }
                }
                Text(texts.server(card.name))
                    .font(.system(size: f, weight: .bold))
                    .lineLimit(2)
            }
            Spacer(minLength: 0)
        }
        .padding(.leading, 0.4 * f)
        .padding(.trailing, 0.55 * f)
        .padding(.vertical, 0.4 * f)
        .foregroundStyle(Theme.ink)
        .background(LinearGradient(stops: [.init(color: .white, location: 0.55), .init(color: Color(hex: 0xF6EFE3), location: 1)],
                                   startPoint: .top, endPoint: .bottom), in: RoundedRectangle(cornerRadius: 20))
        .overlay(RoundedRectangle(cornerRadius: 20).strokeBorder(color, lineWidth: 6))
        .overlay(RoundedRectangle(cornerRadius: 20).inset(by: 6).strokeBorder(.white, lineWidth: 4))
        .shadow(color: .black.opacity(0.35), radius: 8, y: 6)
        .saturation(heist.isUnused(card) ? 0 : 1)
        .opacity(heist.isUnused(card) ? 0.35 : 1)
    }

    private func badge(_ text: String, background: Color, ink: Color) -> some View {
        Text(text.uppercased())
            .font(.system(size: 0.6 * f, weight: .heavy))
            .kerning(0.06 * 0.6 * f)
            .padding(.horizontal, 0.45 * 0.6 * f * 1.6)
            .padding(.vertical, 0.05 * f)
            .background(background, in: Capsule())
            .foregroundStyle(ink)
    }
}
