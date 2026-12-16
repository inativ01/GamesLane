using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Speed;

/// <summary>
/// What a Speed game is waiting for.
/// </summary>
public enum SpeedPhase
{
    /// <summary>The cards are dealt; both players call Flip to start.</summary>
    Ready,

    /// <summary>Both players called; the cards turn up at <see cref="ISpeedGame.FlipAt"/>.</summary>
    Countdown,

    /// <summary>Both players play at once, as fast as they can.</summary>
    Playing,

    /// <summary>The game has ended.</summary>
    Over,
}

/// <summary>
/// A card played: the player, the card and the centre pile it went on.
/// </summary>
public record SpeedPlay(int Player, Card Card, int Pile);

/// <summary>
/// The fixed sizes of Speed.
/// </summary>
public static class SpeedRules
{
    /// <summary>The players.</summary>
    public const int Players = 2;

    /// <summary>The cards in a hand.</summary>
    public const int HandSize = 5;

    /// <summary>The cards dealt to each player (the hand and the draw pile).</summary>
    public const int PlayerCards = 20;

    /// <summary>The cards in each side pile, with the one that starts a centre pile.</summary>
    public const int SidePile = 6;

    /// <summary>The time between both players calling and the cards turning up.</summary>
    public static readonly TimeSpan Countdown = TimeSpan.FromSeconds(3);
}
