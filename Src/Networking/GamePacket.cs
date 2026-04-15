namespace FightMock.Server.Networking;

internal readonly record struct GamePacket(ushort MessageType, int UserId, int MessageCode, byte[] Body);
