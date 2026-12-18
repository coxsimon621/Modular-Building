using UnityEngine;
using System.Collections.Generic;

public enum SurfaceType {Closed, Flat, Center, Line, All};

/*
* Represents one face of a partcell, and it's ability to connect to others.
*/
[System.Serializable]
public class Surface
{
    public SurfaceType type;
    [System.NonSerialized] public Surface connectedSurface = null;
    [System.NonSerialized] public Part part;
    [System.NonSerialized] public Vector3Int localPos;

    public Surface(SurfaceType type) {
        this.type = type;
    }

    public void Init(Part part, Vector3Int localPos) {
        this.part = part;
        this.localPos = localPos;
    }
}
