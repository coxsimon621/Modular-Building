using UnityEngine;
using System.Collections.Generic;

public enum SurfaceType {Closed, Flat, Center, Line, All};

[System.Serializable]
public class Surface
{
    public SurfaceType type;
    [System.NonSerialized] public Surface connectedSurface = null;
    [System.NonSerialized] public Part part;

    public Surface(SurfaceType type) {
        this.type = type;
    }
}
