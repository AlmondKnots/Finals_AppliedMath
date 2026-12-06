using UnityEngine;

// Only job: build a cube mesh. Nothing else needs to know how vertices/triangles/UVs work.
// The cube is CENTERED on its origin, so a TRS matrix at "position" draws the box
// exactly where the AABB collider (centered on "position") is.
public static class CubeMeshBuilder
{
    public static Mesh Build(float width, float height, float depth)
    {
        Mesh mesh = new Mesh();

        float hw = width * 0.5f;
        float hh = height * 0.5f;
        float hd = depth * 0.5f;

        Vector3[] vertices = new Vector3[8]
        {
            // Bottom face
            new Vector3(-hw, -hh, -hd), // 0
            new Vector3( hw, -hh, -hd), // 1
            new Vector3( hw, -hh,  hd), // 2
            new Vector3(-hw, -hh,  hd), // 3
            // Top face
            new Vector3(-hw,  hh, -hd), // 4
            new Vector3( hw,  hh, -hd), // 5
            new Vector3( hw,  hh,  hd), // 6
            new Vector3(-hw,  hh,  hd)  // 7
        };

        int[] triangles = new int[36]
        {
            0, 4, 1,  1, 4, 5,  // front
            2, 6, 3,  3, 6, 7,  // back
            0, 3, 4,  4, 3, 7,  // left
            1, 5, 2,  2, 5, 6,  // right
            0, 1, 3,  3, 1, 2,  // bottom
            4, 7, 5,  5, 7, 6   // top
        };

        Vector2[] uvs = new Vector2[8];
        for (int i = 0; i < 8; i++)
        {
            uvs[i] = new Vector2((vertices[i].x + hw) / width, (vertices[i].z + hd) / depth);
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.uv = uvs;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}