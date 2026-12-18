using UnityEngine;

/*
* A data structure for displaying incorrectly connected parts by location and a description of the problem.
*/
public class IncompatabilityPoint
{
    public Vector3 position;
    public string description;
    public IncompatabilityPoint(Vector3 position, string description) {
        this.position = position;
        this.description = description;
    }
}
