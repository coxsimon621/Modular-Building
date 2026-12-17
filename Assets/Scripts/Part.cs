using System.Collections.Generic;
using UnityEngine;

public class Part : MonoBehaviour
{
    private Vector3Int gridPos;

    public List<PartCell> occupiedCells = new List<PartCell>() { new PartCell(Vector3Int.zero) };
    List<PartCell> originalCells;
    Quaternion currentRotation = Quaternion.identity;
    private bool placed = false;
    public List<Material> originalMaterials = new List<Material>();

    public Vector3Int GetGridPosition() { return gridPos; }
    public bool GetPlaced() { return placed; }

    GameObject originalShapeVariant;
    public List<GameObject> shapeVariants = new List<GameObject>();
    public List<Surface> connections = new List<Surface>();

    public void Init()
    {
        originalShapeVariant = gameObject;
        originalCells = new List<PartCell>();
        foreach (PartCell cell in occupiedCells)
        {
            originalCells.Add(new PartCell(cell.pos)); //these MUST be copies
            cell.Init(this);
        }
        foreach (MeshRenderer childRenderer in GetComponentsInChildren<MeshRenderer>()) originalMaterials.Add(childRenderer.material);
    }

    public void SetPlaced(bool newPlaced, List<Surface> newConnections)
    {
        placed = newPlaced;
        if(placed)
        {
            ToggleCollisions(true);
            SetHolograph(null);
        } else
        {
            ToggleCollisions(false);
        }
        connections = newConnections;
        UpdateConnections();
    }

    void UpdateConnections() {
        foreach(Surface surface in connections) {
            surface.connectedSurface.connectedSurface = surface;
            if(!surface.connectedSurface.part.connections.Contains(surface)) surface.connectedSurface.part.connections.Add(surface);
            surface.connectedSurface.part.UpdateShape();
        }
        UpdateShape();
    }

    public void UpdateShape() {

    }

    void ToggleCollisions(bool on)
    {
        foreach (Collider childCollider in GetComponentsInChildren<Collider>()) childCollider.enabled = on;
        if(on) Physics.SyncTransforms();
    }

    public void SetHolograph(Material m)
    {
        if (m == null)
        {
            List<MeshRenderer> renderers = new List<MeshRenderer>();
            renderers.AddRange(GetComponentsInChildren<MeshRenderer>());
            for (int i = 0; i < originalMaterials.Count; i++)
            {
                renderers[i].material = originalMaterials[i];
            }
        } else
        {
            foreach (MeshRenderer childRenderer in GetComponentsInChildren<MeshRenderer>()) childRenderer.material = m;
        }
    }
    

    public void SetGridPosition(Vector3Int newPos)
    {
        gridPos = newPos;
        transform.position = gridPos;
    }

    public void Rotate(bool xzPlane)
    {
        Quaternion rotation = xzPlane ? Quaternion.Euler(0, 0, 90) : Quaternion.Euler(90, 0, 0);
        currentRotation *= rotation;
        transform.localRotation = currentRotation;
        for (int i = 0; i < originalCells.Count; i++)
        {
            Vector3 rotatedPosition = currentRotation * (Vector3)originalCells[i].pos;
            occupiedCells[i].pos = new Vector3Int(
                Mathf.RoundToInt(rotatedPosition.x),
                Mathf.RoundToInt(rotatedPosition.y),
                Mathf.RoundToInt(rotatedPosition.z)
            );
            occupiedCells[i].RotateSurfaces(currentRotation);
        }
    }

    public static bool CanSurfacesConnect(SurfaceType surfaceA, SurfaceType surfaceB)
    {
        if (surfaceA == SurfaceType.Closed || surfaceB == SurfaceType.Closed) return false;
        if (surfaceA == SurfaceType.All || surfaceB == SurfaceType.All) return true;
        switch(surfaceA) {
            case SurfaceType.Flat:
                switch(surfaceB) {
                    case SurfaceType.Flat:
                        return true;
                    case SurfaceType.Center:
                        return false;
                    case SurfaceType.Line:
                        return true;
                }
                break;
            case SurfaceType.Center:
                switch(surfaceB) {
                    case SurfaceType.Flat:
                        return false;
                    case SurfaceType.Center:
                        return true;
                    case SurfaceType.Line:
                        return false;
                }
                break;
            case SurfaceType.Line:
                switch(surfaceB) {
                    case SurfaceType.Flat:
                        return true;
                    case SurfaceType.Center:
                        return false;
                    case SurfaceType.Line:
                        return true;
                }
                break;
            
        }
        return true;
    }
}