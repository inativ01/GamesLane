import AVFoundation

/// The sounds the TV plays, always on (the TV has no profile): the same notes as `GAME_SOUNDS` in common.js and the games' own sounds (Hearts' and Spades' breaking glass, Hearts' regal doom, Spit's and Speed's
/// countdown), each built the first time it plays and played on an audio engine, several at a time.
@MainActor
final class GameSounds {
    enum Sound: Hashable {
        case card, chip, shuffle, fanfare, victory, defeat, checker, seeds, dice, ohoh, yaniv, protect, caught, glass, doom, burst
        /// A second of Spit's and Speed's countdown, from 0 (3 seconds left).
        case beep(Int)
    }

    static let shared = GameSounds()

    private let engine = AVAudioEngine()
    private var players: [AVAudioPlayerNode] = []
    private var next = 0
    private var buffers: [Sound: AVAudioPCMBuffer] = [:]
    private let format = AVAudioFormat(standardFormatWithSampleRate: SoundSynth.sampleRate, channels: 1)!

    private init() {
        try? AVAudioSession.sharedInstance().setCategory(.ambient)
        for _ in 0..<6 {
            let player = AVAudioPlayerNode()
            engine.attach(player)
            engine.connect(player, to: engine.mainMixerNode, format: format)
            players.append(player)
        }
    }

    func play(_ sound: Sound) {
        if buffers[sound] == nil {
            buffers[sound] = buffer(Self.samples(sound))
        }
        guard let buffer = buffers[sound] else {
            return
        }
        if !engine.isRunning {
            try? engine.start()
        }
        let player = players[next]
        next = (next + 1) % players.count
        player.stop()
        player.scheduleBuffer(buffer)
        player.play()
    }

    /// Plays `sound` after `delay` seconds.
    func play(_ sound: Sound, after delay: Double) {
        guard delay > 0 else {
            play(sound)
            return
        }
        Task {
            try? await Task.sleep(for: .seconds(delay))
            play(sound)
        }
    }

    /// The sound's samples (see `GAME_SOUNDS` in common.js, `playGlassBreak` in tricks.js,
    /// `playRegalDoom` in hearts.js, and `beep` and `burst` in race.js).
    nonisolated static func samples(_ sound: Sound) -> [Float] {
        var synth = SoundSynth()
        switch sound {
        case .card:
            // A card turned: a low, round "tock-tuck".
            synth.tone(0, 440, 0.06, volume: 0.035, to: 220)
            synth.tone(0.06, 330, 0.08, volume: 0.03, to: 165)
        case .chip:
            // A chip taken: a light clink.
            synth.tone(0, 2400, 0.12, volume: 0.1, wave: .triangle)
            synth.tone(0.05, 3200, 0.1, volume: 0.07, wave: .triangle)
        case .shuffle:
            // A riffle: many quick card flicks, then the deck squared with a soft thud.
            for i in 0..<28 {
                synth.noise(Double(i) * 0.032 + Double.random(in: 0...0.01), 0.03, volume: 0.22, frequency: 2800 + Double.random(in: 0...1600), q: 0.8)
            }
            synth.noise(1.0, 0.14, volume: 0.35, filter: .lowpass, frequency: 700)
        case .fanfare:
            // A round won or a highlight: a rising C major arpeggio, its last note held.
            for (frequency, delay, length) in [(523.0, 0.0, 0.18), (659, 0.12, 0.18), (784, 0.24, 0.18), (1047, 0.36, 0.6)] {
                synth.tone(delay, frequency, length, volume: 0.3, wave: .triangle)
            }
        case .victory:
            // The game won: a brass call (three quick Gs, then C), a drum roll under a rising run, and a held C major
            // chord with a last drum hit, about two seconds.
            func brass(_ frequency: Double, _ delay: Double, _ length: Double, _ volume: Double = 0.06) {
                synth.tone(delay, frequency, length, volume: volume, wave: .sawtooth)
                synth.tone(delay, frequency, length, volume: volume * 1.5, wave: .triangle)
            }
            for delay in [0.0, 0.14, 0.28] {
                brass(392, delay, 0.12)
            }
            brass(523, 0.42, 0.36)
            for i in 0..<7 {
                synth.tone(0.8 + Double(i) * 0.035, 95, 0.12, volume: 0.12, to: 55)
            }
            brass(659, 0.8, 0.12)
            brass(784, 0.92, 0.12)
            for frequency in [523.0, 659, 784, 1047] {
                brass(frequency, 1.04, 1.2, 0.045)
            }
            synth.tone(1.04, 90, 0.5, volume: 0.4, to: 45)
        case .defeat:
            // The game lost: four falling brass notes, "wah, wah, wah, wahhh", the last held and sinking, about two
            // seconds.
            for (i, (frequency, delay, length)) in [(392.0, 0.0, 0.34), (370, 0.4, 0.34), (349, 0.8, 0.34), (330, 1.2, 1.0)].enumerated() {
                let to = i == 3 ? 294 : frequency * 0.98
                synth.tone(delay, frequency, length, volume: 0.05, wave: .sawtooth, to: to)
                synth.tone(delay, frequency / 2, length, volume: 0.1, wave: .triangle, to: to / 2)
            }
        case .checker:
            // A checker or a tile set down: a soft, low knock.
            synth.tone(0, 180, 0.07, volume: 0.08)
            synth.noise(0, 0.03, volume: 0.04, filter: .lowpass, frequency: 900)
        case .seeds:
            // Mancala's seeds sown: a handful of pebble clicks (the page clicks once for each seed as it drops).
            for i in 0..<5 {
                let at = Double(i) * 0.09
                synth.noise(at, 0.03, volume: 0.18, frequency: 2600 + Double.random(in: 0...1200), q: 6)
                synth.tone(at, 1300 + Double.random(in: 0...400), 0.04, volume: 0.03, wave: .triangle)
            }
        case .dice:
            // Dice rattling in a cup, then landing.
            for i in 0..<10 {
                let hit = Double(i) * 0.055 + Double.random(in: 0...0.03)
                synth.noise(hit, 0.035, volume: 0.3, frequency: 1400 + Double.random(in: 0...2200), q: 5)
                synth.tone(hit, 600 + Double.random(in: 0...600), 0.03, volume: 0.04, wave: .square)
            }
            for delay in [0.62, 0.74] {
                synth.noise(delay, 0.06, volume: 0.4, frequency: 900, q: 3)
            }
        case .ohoh:
            // A round lost or a setback: two falling notes, "oh-oh", the second lower and longer.
            synth.tone(0, 494, 0.22, volume: 0.12, to: 466)
            synth.tone(0.27, 392, 0.5, volume: 0.12, to: 330)
        case .yaniv:
            // Yaniv is called: a bright brass chord.
            for frequency in [392.0, 523, 659] {
                synth.tone(0, frequency, 0.45, volume: 0.07, wave: .sawtooth)
            }
            for frequency in [523.0, 659, 784] {
                synth.tone(0.3, frequency, 0.7, volume: 0.07, wave: .sawtooth)
            }
        case .protect:
            // A player protects their last card: a rising shimmer.
            for (i, frequency) in [523.0, 784, 1047, 1568].enumerated() {
                synth.tone(Double(i) * 0.07, frequency, 0.35, volume: 0.1, wave: .triangle)
            }
        case .caught:
            // A player is caught without protection: a two-tone alarm.
            for i in 0..<4 {
                synth.tone(Double(i) * 0.15, i % 2 == 1 ? 440 : 622, 0.14, volume: 0.08, wave: .square)
            }
        case .glass:
            // A breaking glass: a sharp crack of noise, then shards ringing high.
            synth.noise(0, 0.3, volume: 0.6, filter: .highpass, frequency: 2200)
            for _ in 0..<10 {
                synth.tone(0.02 + Double.random(in: 0...0.5), 2500 + Double.random(in: 0...5000), 0.08 + Double.random(in: 0...0.2), volume: 0.1)
            }
        case .doom:
            // A regal doom: a slow minor brass call (D, D, F, then A), a low held D minor chord over a timpani roll.
            for (frequency, delay, length) in [(293.7, 0.0, 0.32), (293.7, 0.36, 0.14), (349.2, 0.54, 0.32), (220, 0.92, 0.3)] {
                synth.tone(delay, frequency, length, volume: 0.12, wave: .sawtooth, hold: length * 0.7)
            }
            for frequency in [73.4, 146.8, 174.6, 220] {
                synth.tone(1.25, frequency, 1.8, volume: 0.09, wave: .sawtooth, hold: 1.8 * 0.7)
            }
            for i in 0..<8 {
                synth.tone(1.25 + Double(i) * 0.07, 90, 0.35, volume: i == 0 ? 0.5 : 0.18, to: 50)
            }
        case .beep(let step):
            // A second of the countdown: a beep, a whole tone higher each second.
            let frequency = 440 * pow(2, Double(step * 2) / 12)
            synth.tone(0, frequency, 0.25, volume: 0.16, wave: .square)
            synth.tone(0, frequency / 2, 0.3, volume: 0.1, wave: .triangle)
        case .burst:
            // The cards turn up: a bright chord with a burst of noise.
            for frequency in [523.0, 659, 784, 1047] {
                synth.tone(0, frequency, 0.8, volume: 0.07, wave: .sawtooth)
            }
            synth.noise(0, 0.4, volume: 0.3, frequency: 3000, q: 0.7)
        }
        return synth.samples
    }

    private func buffer(_ samples: [Float]) -> AVAudioPCMBuffer? {
        guard let buffer = AVAudioPCMBuffer(pcmFormat: format, frameCapacity: AVAudioFrameCount(samples.count)),
              let channel = buffer.floatChannelData?[0] else {
            return nil
        }
        buffer.frameLength = AVAudioFrameCount(samples.count)
        samples.withUnsafeBufferPointer { channel.update(from: $0.baseAddress!, count: samples.count) }
        return buffer
    }
}
