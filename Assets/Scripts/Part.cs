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

    public Vector3Int GetGridPosition() { return gridPos; }
    public bool GetPlaced() { return placed; }

    public GameObject revertShape;
    public List<Surface> connections = new List<Surface>();
    public List<ShapeCombination> shapeCombinations = new List<ShapeCombination>();

    // Saves the part's original cell positions, as they will soon be overwritten
    public void Init()
    {
        originalCells = new List<PartCell>();
        foreach (PartCell cell in occupiedCells)
        {
            originalCells.Add(new PartCell(cell.pos)); //these MUST be copies
            cell.Init(this);
        }
    }

    // Change holographic appearance based on whether the part is placed or not yet, and update
    // own and neighbouring part's shapes based on given connections
    public void SetPlaced(bool newPlaced, List<Surface> newConnections)
    {
        placed = newPlaced;
        if (placed)
        {
            ToggleCollisions(true);
            ClearMaterialOverride();
        }
        else
        {
            ToggleCollisions(false);
        }
        connections = newConnections;
        UpdateConnections();
    }

    // Mirror surface connections with the surfaces from other parts. Update own shape and the shapes
    // of all parts that are connected to this one.
    void UpdateConnections()
    {
        foreach (Surface surface in connections)
        {
            surface.connectedSurface.connectedSurface = surface;
            if (!surface.connectedSurface.part.connections.Contains(surface)) surface.connectedSurface.part.connections.Add(surface.connectedSurface);
            surface.connectedSurface.part.UpdateShape();
        }
        UpdateShape();
    }

    // Iterate through every significant potential configuration of connections and test if any exist.
    // If multiple exist, pick the one with the most amount of connections. Then, discard the current
    // gameobject representation and instantiate a new one with the new shape.
    public void UpdateShape()
    {
        if (!placed) return;
        GameObject bestResult = null;
        int bestScore = 0;
        foreach (ShapeCombination combo in shapeCombinations)
        {
            int curScore = 0;
            foreach (KeyValuePair<Vector3Int, SurfaceType> pair in combo.connections)
            {
                bool surfaceFound = false;
                foreach (Surface connection in connections)
                {
                    if (connection.localPos == pair.Key && CanSurfacesConnect(pair.Value, connection.connectedSurface.type))
                    {
                        curScore++;
                        surfaceFound = true;
                    }
                }
                if (!surfaceFound)
                {
                    curScore = int.MinValue;
                    continue;
                }
            }
            if (curScore > bestScore)
            {
                bestResult = combo.result;
                bestScore = curScore;
            }
        }
        if (bestScore == 0)
        {
            bestResult = revertShape;
        }
        ReleaseOverrides(); // the old child renderers are about to be destroyed
        foreach (Transform child in transform)
        {
            child.gameObject.SetActive(false); // Destroy is deferred, so also hide it right away
            Destroy(child.gameObject);
        }
        GameObject childPart = Instantiate(bestResult);
        childPart.transform.SetParent(transform);
        childPart.name = "ChildPart";
        childPart.transform.localPosition = Vector3.zero;
        childPart.transform.localRotation = Quaternion.identity;
        Destroy(childPart.GetComponent<Part>());
        if (overrideActive) ApplyOverride(childPart.GetComponentsInChildren<MeshRenderer>()); // keep any preview/highlight look
    }

    // Enable collider when placed, disabled collider before being placed
    void ToggleCollisions(bool on)
    {
        foreach (Collider childCollider in GetComponentsInChildren<Collider>()) childCollider.enabled = on;
        if (on) Physics.SyncTransforms();
    }

    // Used for the placement preview and the delete highlight
    class MaterialOverride
    {
        public Material[] originals;
        public Material[] clones;
    }
    Dictionary<MeshRenderer, MaterialOverride> overrides = new Dictionary<MeshRenderer, MaterialOverride>();
    bool overrideActive = false;
    Color overrideTint = Color.black;
    float overrideOpacity = 1f;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP
    static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in
    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    // Show this part with the given tint and opacity. Cheap to call every frame with the same values.
    public void SetMaterialOverride(Color tint, float opacity)
    {
        if (overrideActive && tint == overrideTint && Mathf.Approximately(opacity, overrideOpacity)) return;
        overrideActive = true;
        overrideTint = tint;
        overrideOpacity = opacity;
        ApplyOverride(GetComponentsInChildren<MeshRenderer>());
    }

    // Go back to the part's normal materials
    public void ClearMaterialOverride()
    {
        overrideActive = false;
        ReleaseOverrides();
    }

    void ApplyOverride(MeshRenderer[] renderers)
    {
        foreach (MeshRenderer r in renderers)
        {
            MaterialOverride o;
            if (!overrides.TryGetValue(r, out o))
            {
                o = new MaterialOverride();
                o.originals = r.sharedMaterials;
                o.clones = new Material[o.originals.Length];
                for (int i = 0; i < o.originals.Length; i++)
                {
                    if (o.originals[i] == null) continue;
                    o.clones[i] = new Material(o.originals[i]);
                    if (overrideOpacity < 1f) MakeTransparent(o.clones[i]);
                }
                overrides[r] = o;
                r.sharedMaterials = o.clones;
            }
            for (int i = 0; i < o.clones.Length; i++)
            {
                if (o.clones[i] == null) continue;
                if (overrideOpacity < 1f) SetAlpha(o.clones[i], overrideOpacity);
                SetEmission(o.clones[i], o.originals[i], overrideTint);
            }
        }
    }

    // Restore original materials (skipping renderers that no longer exist) and destroy the clones
    void ReleaseOverrides()
    {
        foreach (KeyValuePair<MeshRenderer, MaterialOverride> pair in overrides)
        {
            if (pair.Key != null) pair.Key.sharedMaterials = pair.Value.originals;
            foreach (Material clone in pair.Value.clones)
            {
                if (clone != null) Destroy(clone);
            }
        }
        overrides.Clear();
    }

    void OnDestroy()
    {
        ReleaseOverrides();
    }

    static void MakeTransparent(Material m)
    {
        if (m.HasProperty("_Surface")) // URP
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        else if (m.HasProperty("_Mode")) // Built-in Standard
        {
            m.SetFloat("_Mode", 3f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        }
        else return; // unsupported shader, leave it opaque

        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        m.SetShaderPassEnabled("ShadowCaster", false); // a see-through preview shouldn't cast a solid shadow
    }

    static void SetAlpha(Material m, float alpha)
    {
        int id = m.HasProperty(BaseColorId) ? BaseColorId : ColorId;
        if (!m.HasProperty(id)) return;
        Color c = m.GetColor(id);
        c.a = alpha;
        m.SetColor(id, c);
    }

    // Add tint on top of the original material's own emission (or restore it if tint is black)
    static void SetEmission(Material clone, Material original, Color tint)
    {
        if (!clone.HasProperty(EmissionColorId)) return;
        if (tint.maxColorComponent <= 0.001f)
        {
            clone.SetColor(EmissionColorId, original.GetColor(EmissionColorId));
            if (original.IsKeywordEnabled("_EMISSION")) clone.EnableKeyword("_EMISSION");
            else clone.DisableKeyword("_EMISSION");
        }
        else
        {
            clone.EnableKeyword("_EMISSION");
            clone.globalIlluminationFlags &= ~MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            clone.SetColor(EmissionColorId, original.GetColor(EmissionColorId) + tint);
        }
    }

    // Rotate a Vector3Int as a vector3 and then cast it back to a Vector3Int by rounding each element individually
    public static Vector3Int RotateVector3Int(Vector3Int subject, Quaternion rotate)
    {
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
            occupiedCells[i].pos = RotateVector3Int(originalCells[i].pos, currentRotation);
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
        switch (surfaceA)
        {
            case SurfaceType.Flat:
                switch (surfaceB)
                {
                    case SurfaceType.Flat:
                        return true;
                    case SurfaceType.Center:
                        return false;
                    case SurfaceType.Line:
                        return true;
                }
                break;
            case SurfaceType.Center:
                switch (surfaceB)
                {
                    case SurfaceType.Flat:
                        return false;
                    case SurfaceType.Center:
                        return true;
                    case SurfaceType.Line:
                        return false;
                }
                break;
            case SurfaceType.Line:
                switch (surfaceB)
                {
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