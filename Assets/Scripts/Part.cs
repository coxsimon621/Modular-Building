using System.Collections.Generic;
using UnityEngine;

public class Part : MonoBehaviour
{
    private Vector3Int gridPos;

    public List<PartCell> occupiedCells = new List<PartCell>() { new PartCell(Vector3Int.zero) };
    List<PartCell> originalCells;
    Quaternion currentRotation = Quaternion.identity;
    private bool placed = false;
    [System.NonSerialized] public List<Material> originalMaterials = new List<Material>();

    public Vector3Int GetGridPosition() { return gridPos; }
    public bool GetPlaced() { return placed; }

    public GameObject revertShape;
    public List<Surface> connections = new List<Surface>();
    public List<ShapeCombination> shapeCombinations = new List<ShapeCombination>();

    public void Init()
    {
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
            if(!surface.connectedSurface.part.connections.Contains(surface)) surface.connectedSurface.part.connections.Add(surface.connectedSurface);
            surface.connectedSurface.part.UpdateShape();
        }
        UpdateShape();
    }

    public void UpdateShape() {
        if(!placed) return;
        GameObject bestResult = null;
        int bestScore = 0;
        foreach(ShapeCombination combo in shapeCombinations) {
            int curScore = 0;
            foreach(KeyValuePair<Vector3Int, SurfaceType> pair in combo.connections) {
                bool surfaceFound = false;
                foreach(Surface connection in connections) {
                    if(connection.localPos == pair.Key && CanSurfacesConnect(pair.Value, connection.connectedSurface.type)) {
                        curScore ++;
                        surfaceFound = true;
                    }
                }
                if(!surfaceFound) {
                    curScore = int.MinValue;
                    continue;
                }
            }
            if(curScore > bestScore) {
                bestResult = combo.result;
                bestScore = curScore;
            }
        }
        if(bestScore == 0) {
            bestResult = revertShape;
        }
        foreach (Transform child in transform) Destroy(child.gameObject);
        GameObject childPart = Instantiate(bestResult);
        childPart.transform.SetParent(transform);
        childPart.name = "ChildPart";
        childPart.transform.localPosition = Vector3.zero;
        childPart.transform.localRotation = Quaternion.identity;
        Destroy(childPart.GetComponent<Part>());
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
    
    public static Vector3Int RotateVector3Int(Vector3Int subject, Quaternion rotate) {
        Vector3 rotatedPosition = rotate * (Vector3)subject;
        Vector3Int newVec = new Vector3Int(
            Mathf.RoundToInt(rotatedPosition.x),
            Mathf.RoundToInt(rotatedPosition.y),
            Mathf.RoundToInt(rotatedPosition.z)
        );
        return newVec;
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
            occupiedCells[i].pos = RotateVector3Int(originalCells[i].pos,currentRotation);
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