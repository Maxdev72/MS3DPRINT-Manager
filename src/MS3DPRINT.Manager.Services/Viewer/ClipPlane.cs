using System.Numerics;

namespace MS3DPRINT.Manager.Desktop.Viewer;

/// <summary>
/// Cutting plane perpendicular to a model axis (0 = X, 1 = Y, 2 = Z): what lies beyond <see cref="Offset"/> is cut away,
/// or what lies before it when <see cref="Flip"/> is set.
/// </summary>
public readonly record struct ClipPlane(int Axis, float Offset, bool Flip)
{
    public bool Clips(Vector3 point)
    {
        var coordinate = Axis == 0 ? point.X : Axis == 1 ? point.Y : point.Z;
        return Flip ? coordinate < Offset : coordinate > Offset;
    }
}
