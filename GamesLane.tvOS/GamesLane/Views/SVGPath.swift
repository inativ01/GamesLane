import SwiftUI

/// SVG path data (the `d` of the cards' shapes and roads in common.js) as a SwiftUI path, in the SVG's own units:
/// the commands M, L, H, V, C, A and Z, absolute or relative, with implicit repeats.
enum SVGPath {
    static func path(_ data: String) -> Path {
        var path = Path()
        var tokens = tokenize(data)[...]
        var command: Character = "M"
        var current = CGPoint.zero
        var start = CGPoint.zero
        func number() -> CGFloat {
            guard case .number(let value)? = tokens.first else {
                return 0
            }
            tokens.removeFirst()
            return value
        }
        func point(_ relative: Bool) -> CGPoint {
            let x = number(), y = number()
            return relative ? CGPoint(x: current.x + x, y: current.y + y) : CGPoint(x: x, y: y)
        }
        while let token = tokens.first {
            if case .command(let c) = token {
                command = c
                tokens.removeFirst()
                if c == "Z" || c == "z" {
                    path.closeSubpath()
                    current = start
                    continue
                }
            }
            let relative = command.isLowercase
            switch command.uppercased() {
            case "M":
                current = point(relative)
                start = current
                path.move(to: current)
                // Further pairs after a move are lines.
                command = relative ? "l" : "L"
            case "L":
                current = point(relative)
                path.addLine(to: current)
            case "H":
                current.x = relative ? current.x + number() : number()
                path.addLine(to: current)
            case "V":
                current.y = relative ? current.y + number() : number()
                path.addLine(to: current)
            case "C":
                let c1 = point(relative), c2 = point(relative), end = point(relative)
                path.addCurve(to: end, control1: c1, control2: c2)
                current = end
            case "A":
                let rx = abs(number()), ry = abs(number()), rotation = number(), large = number() != 0, sweep = number() != 0
                let end = point(relative)
                addArc(&path, from: current, to: end, rx: rx, ry: ry, rotation: rotation, large: large, sweep: sweep)
                current = end
            default:
                // An unsupported command: skip its numbers.
                while case .number? = tokens.first {
                    tokens.removeFirst()
                }
            }
        }
        return path
    }

    // An elliptical arc from `start` to `end` (the SVG's endpoint form, turned into its centre form), as curves.
    private static func addArc(_ path: inout Path, from start: CGPoint, to end: CGPoint, rx: CGFloat, ry: CGFloat, rotation: CGFloat,
                               large: Bool, sweep: Bool) {
        guard rx > 0, ry > 0, start != end else {
            path.addLine(to: end)
            return
        }
        let phi = rotation * .pi / 180
        let (cosPhi, sinPhi) = (cos(phi), sin(phi))
        let dx = (start.x - end.x) / 2, dy = (start.y - end.y) / 2
        let x1 = cosPhi * dx + sinPhi * dy, y1 = -sinPhi * dx + cosPhi * dy
        let grow = max(1, sqrt(x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry)))
        let (rx, ry) = (rx * grow, ry * grow)
        let numerator = max(0, rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1)
        let factor = (large == sweep ? -1 : 1) * sqrt(numerator / (rx * rx * y1 * y1 + ry * ry * x1 * x1))
        let cx1 = factor * rx * y1 / ry, cy1 = -factor * ry * x1 / rx
        let center = CGPoint(x: cosPhi * cx1 - sinPhi * cy1 + (start.x + end.x) / 2, y: sinPhi * cx1 + cosPhi * cy1 + (start.y + end.y) / 2)
        func angle(_ ux: CGFloat, _ uy: CGFloat) -> CGFloat { atan2(uy, ux) }
        let startAngle = angle((x1 - cx1) / rx, (y1 - cy1) / ry)
        var delta = angle((-x1 - cx1) / rx, (-y1 - cy1) / ry) - startAngle
        if sweep && delta < 0 {
            delta += 2 * .pi
        } else if !sweep && delta > 0 {
            delta -= 2 * .pi
        }
        let transform = CGAffineTransform(translationX: center.x, y: center.y).rotated(by: phi).scaledBy(x: rx, y: ry)
        var unit = Path()
        unit.addArc(center: .zero, radius: 1, startAngle: .radians(startAngle), endAngle: .radians(startAngle + delta), clockwise: delta < 0)
        path.addPath(unit, transform: transform)
    }

    enum Token: Equatable {
        case command(Character)
        case number(CGFloat)
    }

    static func tokenize(_ data: String) -> [Token] {
        var tokens: [Token] = []
        var number = ""
        func flush() {
            if let value = Double(number) {
                tokens.append(.number(CGFloat(value)))
            }
            number = ""
        }
        for character in data {
            if character.isLetter && character != "e" {
                flush()
                tokens.append(.command(character))
            } else if character == "-" {
                flush()
                number = "-"
            } else if character == "." && number.contains(".") {
                flush()
                number = "."
            } else if character.isNumber || character == "." {
                number.append(character)
            } else {
                flush()
            }
        }
        flush()
        return tokens
    }
}

/// A shape drawn from SVG path data in a `viewBox` (x, y, width, height), scaled to fill its frame.
struct SVGShape: Shape {
    let data: String
    let viewBox: CGRect

    func path(in rect: CGRect) -> Path {
        let scale = min(rect.width / viewBox.width, rect.height / viewBox.height)
        let transform = CGAffineTransform(translationX: rect.midX, y: rect.midY)
            .scaledBy(x: scale, y: scale)
            .translatedBy(x: -viewBox.midX, y: -viewBox.midY)
        return SVGPath.path(data).applying(transform)
    }
}
