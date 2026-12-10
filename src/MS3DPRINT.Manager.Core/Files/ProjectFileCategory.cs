namespace MS3DPRINT.Manager.Core.Files;

public enum ProjectFileCategory
{
    Documents,
    Step,
    Stl,
    ThreeMf,
    ClientFiles,
    /// <summary>Source CAD of the modeller (Fusion, SolidWorks, Blender…): 03_CAO_3D/01_MASTER.</summary>
    Master
}
