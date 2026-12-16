import SwiftUI

/// Confetti over the screen for about 5 seconds each time `trigger` changes (see `celebrate` in common.js): 140
/// pieces in the logo's colors falling from the top, drifting and spinning.
struct ConfettiView: View {
    let trigger: Int

    private struct Piece {
        let x: Double
        let drift: Double
        let spin: Double
        let delay: Double
        let duration: Double
        let color: Color
    }

    private static let colors: [Color] = [0xE6A93C, 0xC2561A, 0x2F7D45, 0x3F6FD8, 0xC0281B, 0x8A4FD8, 0xF4EFE6].map { Color(hex: $0) }
    @State private var pieces: [Piece] = []
    @State private var started = Date.distantPast

    var body: some View {
        TimelineView(.animation(paused: pieces.isEmpty)) { timeline in
            Canvas { context, size in
                let elapsed = timeline.date.timeIntervalSince(started)
                for piece in pieces {
                    let progress = (elapsed - piece.delay) / piece.duration
                    guard progress > 0, progress < 1 else {
                        continue
                    }
                    let x = (piece.x + piece.drift * progress) * size.width
                    let y = -20 + (size.height + 40) * progress
                    var pieceContext = context
                    pieceContext.translateBy(x: x, y: y)
                    pieceContext.rotate(by: .degrees(piece.spin * progress))
                    pieceContext.fill(Path(CGRect(x: -7, y: -11, width: 14, height: 22)), with: .color(piece.color))
                }
            }
        }
        .allowsHitTesting(false)
        .ignoresSafeArea()
        .onChange(of: trigger) {
            started = Date()
            pieces = (0..<140).map { i in
                Piece(x: .random(in: 0...1), drift: .random(in: -0.2...0.2), spin: .random(in: -720...720),
                      delay: .random(in: 0...0.8), duration: 2.4 + .random(in: 0...1.8), color: Self.colors[i % Self.colors.count])
            }
            Task {
                try? await Task.sleep(for: .seconds(5.2))
                if Date().timeIntervalSince(started) >= 5.1 {
                    pieces = []
                }
            }
        }
    }
}

/// Card backs riffled together in the middle of the screen for about 2 seconds each time `trigger` changes (see
/// `showShuffle` in common.js).
struct ShuffleView: View {
    let trigger: Int
    @State private var shown = false
    @State private var together = false

    var body: some View {
        ZStack {
            if shown {
                ForEach(0..<12, id: \.self) { i in
                    let side: CGFloat = i.isMultiple(of: 2) ? -1 : 1
                    CardView(text: nil, size: 50)
                        .rotationEffect(.degrees(together ? 0 : Double(side) * 12))
                        .offset(x: together ? side * 4 : side * 170, y: CGFloat(i / 2) * -3)
                        .animation(.easeInOut(duration: 0.35).delay(Double(i / 2) * 0.12), value: together)
                }
                .transition(.opacity)
            }
        }
        .allowsHitTesting(false)
        .onChange(of: trigger) {
            together = false
            withAnimation { shown = true }
            Task {
                try? await Task.sleep(for: .milliseconds(100))
                together = true
                try? await Task.sleep(for: .seconds(2.2))
                withAnimation { shown = false }
            }
        }
    }
}

/// The banner on screen (`.game-banner` in styles.css): it pops in across the middle of the screen (a small one near the
/// top), holds and fades out; the alarm one shakes.
struct BannerView: View {
    let shown: TvModel.ShownBanner?
    @State private var shake = false

    var body: some View {
        GeometryReader { geometry in
            if let shown {
                let banner = shown.banner
                VStack(spacing: 8) {
                    Text(banner.title).font(.system(size: banner.kind == .small ? 40 : 120, weight: banner.kind == .small ? .heavy : .black))
                    if !banner.text.isEmpty {
                        Text(banner.text).font(.system(size: 36, weight: .bold)).multilineTextAlignment(.center)
                    }
                }
                .padding(.horizontal, banner.kind == .small ? 40 : 70)
                .padding(.vertical, banner.kind == .small ? 14 : 30)
                .frame(maxWidth: 0.9 * geometry.size.width)
                .background(background(banner.kind), in: RoundedRectangle(cornerRadius: banner.kind == .small ? 60 : 30))
                .overlay(RoundedRectangle(cornerRadius: banner.kind == .small ? 60 : 30)
                    .strokeBorder(banner.kind == .small ? Theme.gold : .white.opacity(0.6), lineWidth: 3))
                .foregroundStyle(banner.kind == .gold || banner.kind == .small ? Theme.primaryDark : .white)
                .shadow(color: .black.opacity(0.35), radius: 30, y: 10)
                .offset(x: shake ? 12 : 0)
                .position(x: geometry.size.width / 2, y: banner.kind == .small ? 150 : 0.38 * geometry.size.height)
                .id(shown.id)
                .transition(.asymmetric(insertion: .scale(scale: 0.4).combined(with: .opacity), removal: .opacity))
                .onAppear {
                    guard banner.kind == .caught else {
                        return
                    }
                    withAnimation(.easeInOut(duration: 0.1).repeatCount(4, autoreverses: true).delay(0.25)) { shake = true }
                    Task {
                        try? await Task.sleep(for: .seconds(0.8))
                        shake = false
                    }
                }
            }
        }
        .animation(.spring(duration: 0.4, bounce: 0.4), value: shown)
        .allowsHitTesting(false)
        .ignoresSafeArea()
    }

    private func background(_ kind: Banner.Kind) -> AnyShapeStyle {
        func gradient(_ top: UInt32, _ bottom: UInt32) -> AnyShapeStyle {
            AnyShapeStyle(LinearGradient(colors: [Color(hex: top), Color(hex: bottom)], startPoint: .top, endPoint: .bottom))
        }
        switch kind {
        case .gold: return gradient(0xFFE08A, 0xE6A93C)
        case .assaf: return gradient(0xF3A19A, 0xC0281B)
        case .protect: return gradient(0xA8E0B8, 0x2F7D45)
        case .caught: return gradient(0xF6B26B, 0xC2561A)
        case .small: return AnyShapeStyle(Color.white.opacity(0.95))
        }
    }
}

/// Spit's and Speed's countdown over a dimmed screen (`.spit-countdown` in styles.css): a big 3, 2, 1, each popping in,
/// then the call in gold.
struct CountdownView: View {
    let countdown: TvModel.Countdown

    var body: some View {
        TimelineView(.periodic(from: countdown.started, by: 0.1)) { timeline in
            let left = max(1, TvModel.Countdown.seconds - Int(timeline.date.timeIntervalSince(countdown.started)))
            let text = countdown.finished == nil ? String(left) : countdown.word
            ZStack {
                Color.black.opacity(0.35)
                Text(text)
                    .font(.system(size: countdown.finished == nil ? 480 : 300, weight: .black))
                    .foregroundStyle(countdown.finished == nil ? .white : Theme.gold)
                    .shadow(color: Theme.gold, radius: 20)
                    .shadow(color: .black.opacity(0.6), radius: 24, y: 10)
                    .id(text)
                    .transition(.scale(scale: 1.6).combined(with: .opacity))
            }
            .animation(.easeOut(duration: 0.2), value: text)
        }
        .allowsHitTesting(false)
        .ignoresSafeArea()
    }
}

