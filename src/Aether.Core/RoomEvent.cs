namespace Aether.Core;

internal abstract record RoomEvent : DanmakuProtocol.DecodedEvent;

/// <param name="AccountUid">The account the room is watched with, whose danmaku are the bot's own.</param>
internal sealed record TransportConnected(int DanmakuLengthLimit, long AccountUid) : RoomEvent;

internal sealed record TransportDisconnected : RoomEvent;

internal sealed record RoomConnectionEnded : RoomEvent;

/// <summary>Every message of one frame has been handled, each in its step: what they reset counts its quiet from here
/// (<see cref="QuietTimer.Taken"/>).</summary>
internal sealed record FrameTaken : RoomEvent;
