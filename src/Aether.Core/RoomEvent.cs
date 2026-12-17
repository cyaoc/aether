namespace Aether.Core;

internal abstract record RoomEvent : DanmakuProtocol.DecodedEvent;

/// <param name="AccountUid">The account the room is watched with, whose danmaku are the bot's own.</param>
internal sealed record TransportConnected(int DanmakuLengthLimit, long AccountUid) : RoomEvent;

internal sealed record TransportDisconnected : RoomEvent;

internal sealed record RoomConnectionEnded : RoomEvent;

/// <summary>Every message of one frame has been handled, each in its step, or the frame was cut short: what its messages reset
/// may end its quiet from here on (<see cref="QuietTimer.EndFrame"/>).</summary>
internal sealed record FrameEnded : RoomEvent;
