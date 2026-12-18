using System.Collections.Generic;
using UnityEngine;

/*
* This represents an entire part, which consists of cells, which consist of surfaces.
* The position of this part snaps to a cube grid. Its physical form is represented by
* a child gameobject, and also a list of cells with positions that match that of the gameobject.
* This part can be connected to other parts, and its shape may change depending on the positions
* and types of those connections.
*/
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

    // Saves the part's original materials and cell positions, as they will soon be overwritten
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

    // Change holographic appearance based on whether the part is placed or not yet, and update
    // own and neighbouring part's shapes based on given connections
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

    // Mirror surface connections with the surfaces from other parts. Update own shape and the shapes
    // of all parts that are connected to this one.
    void UpdateConnections() {
        foreach(Surface surface in connections) {
            surface.connectedSurface.connectedSurface = surface;
            if(!surface.connectedSurface.part.connections.Contains(surface)) surface.connectedSurface.part.connections.Add(surface.connectedSurface);
            surface.connectedSurface.part.UpdateShape();
        }
        UpdateShape();
    }

    // Iterate through every significant potential configuration of connections and test if any exist.
    // If multiple exist, pick the one with the most amount of connections. Then, discard the current
    // gameobject representation and instantiate a new one with the new shape.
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

    // Enable collider when placed, disabled collider before being placed
    void ToggleCollisions(bool on)
    {
        foreach (Collider childCollider in GetComponentsInChildren<Collider>()) childCollider.enabled = on;
        if(on) Physics.SyncTransforms();
    }

    // Set the material of all child gameobjects to the holographic material, or, 
    // if m == null, back to their original materials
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
    
    // Rotate a Vector3Int as a vector3 and then cast it back to a Vector3Int by rounding each element individually
    public static Vector3Int RotateVector3Int(Vector3Int subject, Quaternion rotate) {
        Vector3 rotatedPosition = rotate * (Vector3)subject;
        Vector3Int newVec = new Vector3Int(
            Mathf.RoundToInt(rotatedPosition.x),
            Mathf.RoundToInt(rotatedPosition.y),
            Mathf.RoundToInt(rotatedPosition.z)
        );
        return newVec;
    }

    // Set position discretely
    public void SetGridPosition(Vector3Int newPos)
    {
        gridPos = newPos;
        transform.position = gridPos;
    }

    // Rotate gameobject representation and also all cells about the same axis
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

    // Essentially a massive truth table that determines which surfaces can attach to others.
    // This has no real-world basis, it only serves so add a gamey twist to using the package.
    // For example, with the exception of a surface that can connect to anything:
    // - An surface with a circular shape in the middle (such as an axle) can only attach to another surface with 
    // a circular shape in the middle
    // - A surface that contacts another in a straight line down the middle (a window) can connect to another of the same type,
    // or to a regular flat surface, but not a centeral circular one (like an axle)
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