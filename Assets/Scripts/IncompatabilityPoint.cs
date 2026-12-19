using UnityEngine;

public enum IncompatabilityReason { Unspecified, Overlap, NoValidConnection, SurfaceMismatch }

/*
* A data structure describing an incorrectly connected part: where it happened, which part
* caused it, and a human-readable explanation (shown in the placement tooltip).
*/
public class IncompatabilityPoint
{
    public Vector3 position;
    public string description;

    public IncompatabilityReason reason = IncompatabilityReason.Unspecified;

    public Part source;

    public Vector3? otherPosition = null;
    public SurfaceType? surfaceA = null;
    public SurfaceType? surfaceB = null;

    // Old slop kept for compatibility
    public IncompatabilityPoint(Vector3 position, string description)
    {
        this.position = position;
        this.description = description;
    }

    // Two cells occupy the same grid position.
    public static IncompatabilityPoint Overlap(Part source, Vector3 position, string partNameA, string partNameB)
    {
        return new IncompatabilityPoint(position,
            partNameA + " overlaps " + partNameB + ".")
        {
            reason = IncompatabilityReason.Overlap,
            source = source
        };
    }

    // The part touches nothing it can connect to.
    public static IncompatabilityPoint NoValidConnection(Part source, Vector3 position, string partName)
    {
        return new IncompatabilityPoint(position,
            partName + " is not touching any surface it can connect to.")
        {
            reason = IncompatabilityReason.NoValidConnection,
            source = source
        };
    }

    // Two touching surfaces cannot connect. The description states which surface types clashed and why.
    public static IncompatabilityPoint SurfaceMismatch(Part source,
        Vector3 positionA, SurfaceType typeA, string partNameA,
        Vector3 positionB, SurfaceType typeB, string partNameB)
    {
        string text = partNameA + " (" + typeA + ") cannot connect to "
                      + partNameB + " (" + typeB + "): " + ExplainMismatch(typeA, typeB);
        return new IncompatabilityPoint(positionA, text)
        {
            reason = IncompatabilityReason.SurfaceMismatch,
            source = source,
            otherPosition = positionB,
            surfaceA = typeA,
            surfaceB = typeB
        };
    }

    // Human-readable reason matching the rules in Part.CanSurfacesConnect.
    public static string ExplainMismatch(SurfaceType a, SurfaceType b)
    {
        if (a == SurfaceType.Closed && b == SurfaceType.Closed) return "both surfaces are closed.";
        if (a == SurfaceType.Closed || b == SurfaceType.Closed) return "a closed surface cannot connect to anything.";

        if (a == SurfaceType.Center || b == SurfaceType.Center)
        {
            return "a central circular surface only connects to another central circular surface "
                   + "(or an unrestricted one).";
        }
        return "these surface types are not compatible.";
    }
}