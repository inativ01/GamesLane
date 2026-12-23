import Foundation

/// The game's own state in a session's public state, for every game the TV shows, by the session's game type.
enum TvGame: Equatable {
    case wolfAndSheep(WolfAndSheepState)
    case mancala(MancalaState)
    case nineMensMorris(NineMensMorrisState)
    case ticTacToe(TicTacToeState)
    case pokerHeist(PokerHeistState)
    case backgammon(BackgammonState)
    case richManPoorMan(RichManPoorManState)
    case fiveDice(FiveDiceState)
    case finalCard(FinalCardState)
    case yaniv(YanivState)
    case hearts(HeartsState)
    case spades(SpadesState)
    case dominoes(DominoesState)
    case rummy(RummyState)
    case spit(SpitState)
    case speed(SpeedState)
    case canasta(CanastaState)

    /// The game in a session state's JSON, or nil when it has none or the game type is unknown.
    static func decode(_ gameType: String, from data: Data) -> TvGame? {
        func game<T: Decodable>(_ type: T.Type) -> T? {
            (try? JSONDecoder.gamesLane.decode(GameEnvelope<T>.self, from: data))?.game
        }
        switch gameType {
        case "WolfAndSheep": return game(WolfAndSheepState.self).map(TvGame.wolfAndSheep)
        case "Mancala": return game(MancalaState.self).map(TvGame.mancala)
        case "NineMensMorris": return game(NineMensMorrisState.self).map(TvGame.nineMensMorris)
        case "TicTacToe": return game(TicTacToeState.self).map(TvGame.ticTacToe)
        case "PokerHeist": return game(PokerHeistState.self).map(TvGame.pokerHeist)
        case "Backgammon": return game(BackgammonState.self).map(TvGame.backgammon)
        case "RichManPoorMan": return game(RichManPoorManState.self).map(TvGame.richManPoorMan)
        case "FiveDice": return game(FiveDiceState.self).map(TvGame.fiveDice)
        case "FinalCard": return game(FinalCardState.self).map(TvGame.finalCard)
        case "Yaniv": return game(YanivState.self).map(TvGame.yaniv)
        case "Hearts": return game(HeartsState.self).map(TvGame.hearts)
        case "Spades": return game(SpadesState.self).map(TvGame.spades)
        case "Dominoes": return game(DominoesState.self).map(TvGame.dominoes)
        case "TileRummy", "ClassicRummy": return game(RummyState.self).map(TvGame.rummy)
        case "Spit": return game(SpitState.self).map(TvGame.spit)
        case "Speed": return game(SpeedState.self).map(TvGame.speed)
        case "Canasta": return game(CanastaState.self).map(TvGame.canasta)
        default: return nil
        }
    }
}
