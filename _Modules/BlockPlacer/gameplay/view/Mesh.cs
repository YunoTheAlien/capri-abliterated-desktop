using System.Numerics;

namespace BlockPlacer.Rendering;

public readonly record struct Vertex(Vector3 Position, Vector3 Normal, uint Argb);
public sealed record Mesh(ReadOnlyMemory<Vertex> Vertices,ReadOnlyMemory<int> Indices);
public readonly record struct Instance(Mesh Mesh, Matrix4x4 Transform, float Opacity);
