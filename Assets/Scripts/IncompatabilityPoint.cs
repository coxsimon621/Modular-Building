using UnityEngine;

public class IncompatabilityPoint
{
    public Vector3 position;
    public string description;
    public IncompatabilityPoint(Vector3 position, string description) {
        this.position = position;
        this.description = description;
    }
}
