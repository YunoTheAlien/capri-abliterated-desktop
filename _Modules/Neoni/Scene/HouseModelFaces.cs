using System.Windows.Media.Media3D;

namespace BlockPlacer.Workshop;

// House shares ExplorerModel but has no terrain renderer. Keep the original
// faces and their picking offsets, just as before BlockPlacer joined faces.
internal static class LandView
{
    internal static MeshGeometry3D JoinedModel(MeshGeometry3D geometry, List<int>? stops) => geometry;
}
