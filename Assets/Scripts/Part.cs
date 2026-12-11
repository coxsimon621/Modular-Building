using System.Collections.Generic;
using UnityEngine;

public class Part : MonoBehaviour
{
    private Vector3Int gridPos;

    public List<Vector3Int> occupiedCells = new List<Vector3Int>() { Vector3Int.zero };
    List<Vector3Int> originalCells;
    Quaternion currentRotation = Quaternion.identity;
    private bool placed = false;
    public GameManager gm;
    public List<Material> originalMaterials = new List<Material>();

    public Vector3Int GetGridPosition() { return gridPos; }
    public bool GetPlaced() { return placed; }

    public void Init()
    {
        originalCells = new List<Vector3Int>(occupiedCells);
        MeshRenderer topRenderer = GetComponent<MeshRenderer>();
        if (topRenderer != null) originalMaterials.Add(topRenderer.material);
        foreach (MeshRenderer childRenderer in GetComponentsInChildren<MeshRenderer>()) originalMaterials.Add(childRenderer.material);
    }

    public void SetPlaced(bool newPlaced)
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
    }

    void ToggleCollisions(bool on)
    {
        Collider topCollider = GetComponent<Collider>();
        if (topCollider != null) topCollider.enabled = false;
        foreach (Collider childCollider in GetComponentsInChildren<Collider>()) childCollider.enabled = on;
    }

    public void SetHolograph(Material m)
    {
        if (m == null)
        {
            List<MeshRenderer> renderers = new List<MeshRenderer>();
            MeshRenderer topRenderer = GetComponent<MeshRenderer>();
            if (topRenderer != null) renderers.Add(topRenderer);
            renderers.AddRange(GetComponentsInChildren<MeshRenderer>());
            for (int i = 0; i < originalMaterials.Count; i++)
            {
                renderers[i].material = originalMaterials[i];
                Debug.Log(renderers[i].material);
            }
        } else
        {
            MeshRenderer topRenderer = GetComponent<MeshRenderer>();
            if (topRenderer != null) topRenderer.material = m;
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
            Vector3 rotatedCell = currentRotation * (Vector3)originalCells[i];
            occupiedCells[i] = new Vector3Int(Mathf.RoundToInt(rotatedCell.x), Mathf.RoundToInt(rotatedCell.y), Mathf.RoundToInt(rotatedCell.z));
        }
    }
}