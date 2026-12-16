using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class PartCell
{
    public Vector3Int pos;
    [SerializeField] public Dictionary<Vector3Int, SurfaceType> surfaces = new Dictionary<Vector3Int, SurfaceType>
        {
            { Vector3Int.left, SurfaceType.Closed },
            { Vector3Int.right, SurfaceType.Closed },
            { Vector3Int.up, SurfaceType.Closed },
            { Vector3Int.down, SurfaceType.Closed },
            { Vector3Int.forward, SurfaceType.Closed },
            { Vector3Int.back, SurfaceType.Closed }
        };

    private Dictionary<Vector3Int, SurfaceType> originalSurfaces;

    public PartCell(Vector3Int pos)
    {
        this.pos = pos;
    }

    public void RotateSurfaces(Quaternion currentRotation)
    {
        if(originalSurfaces == null) originalSurfaces = new Dictionary<Vector3Int, SurfaceType>(surfaces);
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