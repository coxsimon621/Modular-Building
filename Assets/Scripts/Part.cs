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

    public Vector3Int GetGridPosition() { return gridPos; }
    public bool GetPlaced() { return placed; }

    void Start()
    {
        originalCells = new List<Vector3Int>(occupiedCells);
    }

    public void SetPlaced(bool newPlaced)
    {
        placed = newPlaced;
        if(placed)
        {
            //todo
        } else
        {
            Collider topCollider = GetComponent<Collider>();
            if (topCollider != null) topCollider.enabled = false;
            foreach (Collider childCollider in GetComponentsInChildren<Collider>()) childCollider.enabled = false;
        }
    }

    public void SetHolograph(Material m)
    {
        foreach (MeshRenderer childRenderer in GetComponentsInChildren<MeshRenderer>()) childRenderer.material = m;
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