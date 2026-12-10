using UnityEngine;

public class Part : MonoBehaviour
{
    private Vector3Int gridPos;
    public Vector3Int dimensions = Vector3Int.one;
    public Vector3Int GetGridPosition() { return gridPos; }
    
    public void SetGridPosition(Vector3Int newPos)
    {
        gridPos = newPos;
        transform.position = gridPos;
    }
}
