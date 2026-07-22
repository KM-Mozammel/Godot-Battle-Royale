using Godot;

public partial class BulletTracer : Node3D
{
	public void Setup(Vector3 start, Vector3 end)
	{
		var immediateMesh = new ImmediateMesh();
		var meshInst = new MeshInstance3D { Mesh = immediateMesh };

		var mat = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			AlbedoColor = new Color(1.0f, 0.85f, 0.3f, 0.9f), // সোনালী হলুদ আভা
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha
		};
		meshInst.MaterialOverride = mat;

		immediateMesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
		immediateMesh.SurfaceAddVertex(start);
		immediateMesh.SurfaceAddVertex(end);
		immediateMesh.SurfaceEnd();

		AddChild(meshInst);

		// 0.06 সেকেন্ড পর অটো মুছে যাবে
		GetTree().CreateTimer(0.06f).Timeout += () => QueueFree();
	}
}
