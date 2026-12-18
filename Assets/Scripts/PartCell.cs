using System.Collections.Generic;
using UnityEngine;

/*
* Represents a 1x1x1 segment of a part. This occupies exactly one cell in the grid.
* Contains 6 surfaces (1 for each face).
*/
[System.Serializable]
public class PartCell
{
    public Vector3Int pos;
    [System.NonSerialized] public Part part;
    [SerializeField] public Dictionary<Vector3Int, Surface> surfaces = new Dictionary<Vector3Int, Surface>
        {
            { Vector3Int.left, new Surface(SurfaceType.All) },
            { Vector3Int.right, new Surface(SurfaceType.All) },
            { Vector3Int.up, new Surface(SurfaceType.All) },
            { Vector3Int.down, new Surface(SurfaceType.All) },
            { Vector3Int.forward, new Surface(SurfaceType.All) },
            { Vector3Int.back, new Surface(SurfaceType.All) }
        };

    private Dictionary<Vector3Int, Surface> originalSurfaces;

    public PartCell(Vector3Int pos)
    {
        this.pos = pos;
    }

    public void Init(Part part) {
        this.part = part;
        foreach(KeyValuePair<Vector3Int, Surface> pair in surfaces) {
            pair.Value.Init(part,pos + pair.Key);
        }
    }

    //Update positions of surfaces when the parent part rotates. Rotations must be strictly around one axis and
    //must be only in increments of 90 degrees
    public void RotateSurfaces(Quaternion currentRotation)
    {
        if(originalSurfaces == null) originalSurfaces = new Dictionary<Vector3Int, Surface>(surfaces);
        surfaces.Clear();
        foreach (var surface in originalSurfaces)
        {
            Vector3 direction = currentRotation * (Vector3)surface.Key;
            Vector3Int newDirection = new Vector3Int(
                Mathf.RoundToInt(direction.x),
                Mathf.RoundToInt(direction.y),
                Mathf.RoundToInt(direction.z)
            );
            surfaces[newDirection] = surface.Value;
        }
    }
}