using System.Runtime.InteropServices;

namespace MS3DPRINT.Manager.Desktop.Viewer;

/// <summary>
/// A mesh as one binary block for the web viewer (viewer.js): vertex count and index count (int32), then the positions
/// (3 float32 per vertex) and the triangle indices (uint32), all little-endian. Normals are left to the GPU (flat shading).
/// </summary>
public static class MeshPacket
{
    public static byte[] Write(MeshModel mesh)
    {
        var positions = MemoryMarshal.AsBytes(mesh.Positions.AsSpan());
        var indices = MemoryMarshal.AsBytes(mesh.Indices.AsSpan());
        var packet = new byte[8 + positions.Length + indices.Length];
        BitConverter.TryWriteBytes(packet.AsSpan(0), mesh.Positions.Length);
        BitConverter.TryWriteBytes(packet.AsSpan(4), mesh.Indices.Length);
        positions.CopyTo(packet.AsSpan(8));
        indices.CopyTo(packet.AsSpan(8 + positions.Length));
        return packet;
    }
}
