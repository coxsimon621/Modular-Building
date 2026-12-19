using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TMPro;
using System.Diagnostics;

/*
* This is the entry point for the rest of the program. GameManager handles manipulation of parts,
* keeps track of the total list of parts, and adds incompatabilityPoints when parts do not connect properly.
*/
public class GameManager : MonoBehaviour
{
    public Camera cam;
    public GameObject startingPartPref;
    Part placePart;
    Vector3 nearestCenter = Vector3.zero;
    List<Part> parts = new List<Part>();
    public Material holographBlue;
    public Material holographRed;
    public TMP_Dropdown partSelector;
    List<Part> partsCatalogue = new List<Part>();
    List<IncompatabilityPoint> incompatabilityPoints = new List<IncompatabilityPoint>();
    public List<string> partFolderNames = new List<string>();

    // Tooltip UI (assign in inspector): a panel RectTransform containing a TMP_Text label.
    public RectTransform tooltip;
    public TMP_Text tooltipLabel;
    public Vector2 tooltipOffset = new Vector2(16, -16);
    bool placePartValid = true;

    // Highlight for the placed part under the cursor (the one right click would delete).
    // Falls back to holographRed if left empty.
    public Material deleteHighlight;
    Part hoveredPart;
    Dictionary<MeshRenderer, Material[]> hoverOriginals = new Dictionary<MeshRenderer, Material[]>();

    // Controls help panel, built at runtime on the same canvas as the part selector.
    public Vector2 controlsHelpOffset = new Vector2(10, -10);
    const string controlsText =
        "<b>Controls</b>\n" +
        "<color=#FFD54A><b>Left click</b></color>  Place part\n" +
        "<color=#FFD54A><b>Right click</b></color>  Remove part under cursor\n" +
        "<color=#FFD54A><b>Q</b></color>  Rotate (Z axis)\n" +
        "<color=#FFD54A><b>E</b></color>  Rotate (X axis)\n" +
        "<color=#FFD54A><b>Middle mouse + drag</b></color>  Orbit camera\n" +
        "<color=#FFD54A><b>Scroll</b></color>  Zoom";

    /**
    * Place first part and populate part selector with parts from project folder.
    **/
    void Start()
    {
        InitStartingPart();
        ReadParts();
        InitPartSelector();
        NewPlacePart(partSelector.value);
        InitTooltip();
        InitControlsHelp();
    }

    // Build a small always-visible panel in the top left listing the controls
    void InitControlsHelp()
    {
        Canvas canvas = partSelector.GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            UnityEngine.Debug.LogWarning("GameManager: no Canvas found above partSelector, controls help not created.");
            return;
        }
        canvas = canvas.rootCanvas;
        const float pad = 10f;

        GameObject panel = new GameObject("ControlsHelp", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        panel.transform.SetParent(canvas.transform, false);
        UnityEngine.UI.Image bg = panel.GetComponent<UnityEngine.UI.Image>();
        bg.color = new Color(0f, 0f, 0f, 0.55f);
        bg.raycastTarget = false;

        GameObject textObj = new GameObject("Text", typeof(RectTransform));
        textObj.transform.SetParent(panel.transform, false);
        TextMeshProUGUI label = textObj.AddComponent<TextMeshProUGUI>();
        label.fontSize = 18;
        label.color = Color.white;
        label.raycastTarget = false;
        label.text = controlsText;

        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(pad, pad);
        textRect.offsetMax = new Vector2(-pad, -pad);

        Vector2 textSize = label.GetPreferredValues(controlsText);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0, 1);
        panelRect.pivot = new Vector2(0, 1);
        panelRect.anchoredPosition = controlsHelpOffset;
        panelRect.sizeDelta = new Vector2(textSize.x + 4f + pad * 2f, textSize.y + pad * 2f);
    }

    // Hide the tooltip n make sure it never blocks mouse clicks
    void InitTooltip()
    {
        if (tooltip == null) return;
        tooltip.pivot = new Vector2(0, 1);
        foreach (UnityEngine.UI.Graphic g in tooltip.GetComponentsInChildren<UnityEngine.UI.Graphic>()) g.raycastTarget = false;
        tooltip.gameObject.SetActive(false);
    }

    //Add first part to scene based on startingPartPref
    void InitStartingPart()
    {
        Part startingPart = GameObject.Instantiate(startingPartPref).GetComponent<Part>();
        startingPart.Init();
        startingPart.SetGridPosition(Vector3Int.zero);
        parts.Add(startingPart);
        startingPart.SetPlaced(true, new List<Surface>());
    }

    // Read parts from Parts folder into partsCatalogue (to be shown in the dropdown menu)
    void ReadParts()
    {
        foreach (string folderName in partFolderNames)
        {
            GameObject[] files = Resources.LoadAll<GameObject>("Parts/" + folderName + "/Main");
            partsCatalogue.Add(files[0].GetComponent<Part>());
        }
    }

    // Populate dropdown with all part selections
    void InitPartSelector()
    {
        foreach (Part p in partsCatalogue)
        {
            partSelector.options.Add(new TMP_Dropdown.OptionData(p.name));
        }
        partSelector.value = 0;
        partSelector.onValueChanged.AddListener(NewPlacePart);
        partSelector.RefreshShownValue();
    }

    // Move, rotate, place, or remove part based on user input. Write any necessary errors to incompatabilityPoints.
    void Update()
    {
        incompatabilityPoints.Clear();
        MovePlacePart();
        ListenForRotate();
        ListenForPlace();
        ListenForRemove();
        SetPlacePartHolograph();
        UpdateTooltip();
        UpdateHoverHighlight();
        CheckStructureConnection();
    }

    // Keep incompatilibty tooltip next to cursor
    void UpdateTooltip()
    {
        if (tooltip == null) return;
        bool pointerOverUI = UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
        if (placePart == null || placePart.GetPlaced() || placePartValid || pointerOverUI)
        {
            tooltip.gameObject.SetActive(false);
            return;
        }
        List<string> reasons = new List<string>();
        foreach (IncompatabilityPoint point in incompatabilityPoints)
        {
            if (point.source == placePart && !reasons.Contains(point.description)) reasons.Add(point.description);
        }
        if (reasons.Count == 0)
        {
            tooltip.gameObject.SetActive(false);
            return;
        }
        tooltipLabel.text = string.Join("\n", reasons);
        tooltip.gameObject.SetActive(true);
        tooltip.position = (Vector2)Input.mousePosition + tooltipOffset;
    }

    // Highlight the placed part under the cursor so it's clear what right click will delete
    void UpdateHoverHighlight()
    {
        Material highlight = deleteHighlight != null ? deleteHighlight : holographRed;
        if (highlight == null) return;

        Part target = GetHoveredPart();
        if (target == null)
        {
            if (hoverOriginals.Count > 0) ClearHoverHighlight();
            hoveredPart = null;
            return;
        }
        // Also reapply if the part's child model was swapped out by UpdateShape
        if (target != hoveredPart || !HoverIsCurrent())
        {
            ClearHoverHighlight();
            ApplyHoverHighlight(target, highlight);
        }
    }

    // The placed part under the cursor that right click would remove, or null
    Part GetHoveredPart()
    {
        if (parts.Count <= 1) return null; // matches RemoveSelectedPart, nothing can be removed
        if (UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return null;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit, 100))
        {
            Part p = hit.transform.gameObject.GetComponentInParent<Part>();
            if (p != null && p != placePart && parts.Contains(p)) return p;
        }
        return null;
    }

    // True if every renderer on the hovered part is already highlighted
    bool HoverIsCurrent()
    {
        foreach (MeshRenderer r in hoveredPart.GetComponentsInChildren<MeshRenderer>())
        {
            if (!hoverOriginals.ContainsKey(r)) return false;
        }
        return true;
    }

    void ApplyHoverHighlight(Part target, Material highlight)
    {
        hoveredPart = target;
        foreach (MeshRenderer r in target.GetComponentsInChildren<MeshRenderer>())
        {
            Material[] original = r.sharedMaterials;
            hoverOriginals[r] = original;
            Material[] swapped = new Material[original.Length];
            for (int i = 0; i < swapped.Length; i++) swapped[i] = highlight;
            r.sharedMaterials = swapped;
        }
    }

    // Put the original materials back (skipping renderers that were destroyed)
    void ClearHoverHighlight()
    {
        foreach (KeyValuePair<MeshRenderer, Material[]> pair in hoverOriginals)
        {
            if (pair.Key != null) pair.Key.sharedMaterials = pair.Value;
        }
        hoverOriginals.Clear();
    }

    //Add incompatability points to any part that is not properly connected
    void CheckStructureConnection()
    {
        foreach (Part part in parts)
        {
            ValidPartLocation(part); //don't do anything with result, incompatability points will be added
        }
    }

    // Set the material of the current part to be placed based on whether it is in a valid placement location or not
    void SetPlacePartHolograph()
    {
        if (placePart.GetPlaced()) return;
        placePartValid = ValidPartLocation(placePart);
        placePart.SetHolograph(placePartValid ? holographBlue : holographRed);
    }

    // Add the current part to the list of all parts and create a new part to be moved/placed
    void FinalizePlacement()
    {
        placePart.SetPlaced(true, MatchingSurfaces(placePart));
        parts.Add(placePart);
        NewPlacePart(partSelector.value);
    }

    // Remove previous placePart, if it exists, and create a new one at 0,0,0
    void NewPlacePart(int partIndex)
    {
        if (placePart != null && !placePart.GetPlaced())
        {
            Destroy(placePart.gameObject);
            parts.Remove(placePart);
        }
        placePart = GameObject.Instantiate(partsCatalogue[partIndex]).GetComponent<Part>();
        placePart.Init();
        placePart.SetGridPosition(Vector3Int.zero);
        placePart.SetPlaced(false, new List<Surface>());
    }

    // Returns true if the part does not overlap any other parts and it has a valid 
    // connection with at least 1 other surface
    bool ValidPartLocation(Part exclude)
    {
        return !PartOverlapsOthers(exclude) && MatchingSurfaces(exclude).Count > 0;
    }

    // Returns a list of all surfaces that can connect to a surface of an adjacent part
    List<Surface> MatchingSurfaces(Part exclude)
    {
        List<Surface> connectionAccumulator = new List<Surface>();
        bool foundMismatch = false;
        foreach (PartCell selectedCell in exclude.occupiedCells)
        {
            foreach (KeyValuePair<Vector3Int, Surface> surface in selectedCell.surfaces)
            {
                foreach (Part part in parts)
                {
                    if (part == exclude) continue;
                    foreach (PartCell existingCell in part.occupiedCells)
                    {
                        if ((selectedCell.pos + exclude.GetGridPosition() + surface.Key).Equals(existingCell.pos + part.GetGridPosition()))
                        {
                            Surface other = existingCell.surfaces[surface.Key * -1];
                            if (Part.CanSurfacesConnect(surface.Value.type, other.type))
                            {
                                surface.Value.connectedSurface = other;
                                connectionAccumulator.Add(surface.Value);
                            }
                            else
                            {
                                surface.Value.connectedSurface = null;
                                foundMismatch = true;
                                incompatabilityPoints.Add(IncompatabilityPoint.SurfaceMismatch(exclude,
                                    selectedCell.pos + exclude.GetGridPosition(), surface.Value.type, PartName(exclude),
                                    existingCell.pos + part.GetGridPosition(), other.type, PartName(part)));
                            }
                        }
                    }
                }
            }
        }
        if (connectionAccumulator.Count == 0 && !foundMismatch) incompatabilityPoints.Add(IncompatabilityPoint.NoValidConnection(exclude, exclude.GetGridPosition(), PartName(exclude)));
        return connectionAccumulator;
    }

    // Remove "(Clone)" suffix
    static string PartName(Part p)
    {
        return p.name.Replace("(Clone)", "").Trim();
    }

    // Returns true if at least one of this part's cells is in the same position as a cell of another part
    bool PartOverlapsOthers(Part exclude)
    {
        foreach (PartCell placeCell in exclude.occupiedCells)
        {
            foreach (Part part in parts)
            {
                if (part == exclude) continue;
                foreach (PartCell existingCell in part.occupiedCells)
                {
                    if ((placeCell.pos + exclude.GetGridPosition()).Equals(existingCell.pos + part.GetGridPosition()))
                    {
                        incompatabilityPoints.Add(IncompatabilityPoint.Overlap(exclude, exclude.GetGridPosition() + placeCell.pos, PartName(exclude), PartName(part)));
                        return true;
                    }
                }
            }
        }
        return false;
    }

    // Casts a ray from the camera to the mouse. If it collides with a part, move the placePart to
    // the position away the collided surface, rounded to the nearest grid cell.
    void MovePlacePart()
    {
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit, 100))
        {
            Part collidedPart = hit.transform.gameObject.GetComponentInParent<Part>();
            if (collidedPart == null) return;
            Vector3Int nearestGridCenter = NearestGridCenter(hit.point, collidedPart);
            Vector3 centerToHit = hit.point - nearestGridCenter;
            Vector3Int centerToHitSimplified = SimplifyDirection(centerToHit);
            Vector3Int newPosition = nearestGridCenter + centerToHitSimplified;
            if (newPosition != placePart.GetGridPosition())
            {
                placePart.SetGridPosition(nearestGridCenter + centerToHitSimplified);
                nearestCenter = nearestGridCenter;
            }
        }
    }

    // Rotate placePart about z axis if Q is pressed, about x axis if E is pressed
    void ListenForRotate()
    {
        if (Input.GetKeyDown(KeyCode.Q))
        {
            placePart.Rotate(true);
        }
        if (Input.GetKeyDown(KeyCode.E))
        {
            placePart.Rotate(false);
        }

    }

    // Places part when left mouse button pressed, if part is in a location possible to be placed in
    void ListenForPlace()
    {
        if (!UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            if (Input.GetMouseButtonDown(0) && ValidPartLocation(placePart))
            {
                FinalizePlacement();
            }
        }
    }

    // Remove the part that is selected by the cursor if right mouse button pressed
    void ListenForRemove()
    {
        if (!UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            if (Input.GetMouseButtonDown(1))
            {
                RemoveSelectedPart();
            }
        }
    }

    // Cast a ray from the camera to the cursor. Remove the part intersected by the ray,
    // and disconnect all surfaces from adjacent parts. Update the shapes of all
    // adjacent parts.
    void RemoveSelectedPart()
    {
        if (parts.Count <= 1) return;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit, 100))
        {
            Part collidedPart = hit.transform.gameObject.GetComponentInParent<Part>();
            if (collidedPart == null) return;
            foreach (Surface surface in collidedPart.connections)
            {
                surface.connectedSurface.connectedSurface = null;
                surface.connectedSurface.part.connections.Remove(surface.connectedSurface);
                surface.connectedSurface.part.UpdateShape();
            }
            parts.Remove(collidedPart);
            Destroy(collidedPart.gameObject);
        }
    }

    // Round 3d position to the nearest grid cell in all cells inside of part p
    public static Vector3Int NearestGridCenter(Vector3 inPos, Part p)
    {
        Vector3Int closest = p.GetGridPosition();
        float closestDist = float.MaxValue;
        foreach (PartCell occupiedCell in p.occupiedCells)
        {
            Vector3Int tempGridCell = occupiedCell.pos + p.GetGridPosition();
            float tempDist = (inPos - tempGridCell).magnitude;
            if (tempDist < closestDist)
            {
                closestDist = tempDist;
                closest = tempGridCell;
            }
        }
        return closest;
    }

    // Turn a vector into a unit Vector3Int based on it's most significant element
    public static Vector3Int SimplifyDirection(Vector3 dir)
    {
        if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y) && Mathf.Abs(dir.x) > Mathf.Abs(dir.z))
        {
            return (int)Mathf.Sign(dir.x) * Vector3Int.right;
        }
        else if (Mathf.Abs(dir.y) > Mathf.Abs(dir.x) && Mathf.Abs(dir.y) > Mathf.Abs(dir.z))
        {
            return (int)Mathf.Sign(dir.y) * Vector3Int.up;
        }
        else
        {
            return (int)Mathf.Sign(dir.z) * Vector3Int.forward;
        }
    }

    private void OnDrawGizmos()
    {
        if (placePart == null) return;

        foreach (PartCell occupiedCell in placePart.occupiedCells)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireCube(occupiedCell.pos + placePart.GetGridPosition(), Vector3.one);
            foreach (KeyValuePair<Vector3Int, Surface> surface in occupiedCell.surfaces)
            {
                if (surface.Value.type == SurfaceType.Closed) continue;
                if (surface.Value.type == SurfaceType.Flat) Gizmos.color = Color.orange;
                if (surface.Value.type == SurfaceType.Center) Gizmos.color = Color.purple;
                if (surface.Value.type == SurfaceType.All) Gizmos.color = Color.red;
                Gizmos.DrawSphere(occupiedCell.pos + placePart.GetGridPosition() + (Vector3)surface.Key * 0.5f, 0.15f);
            }
        }

        Gizmos.color = Color.green;
        foreach (Part part in parts)
        {
            foreach (PartCell occupiedCell in part.occupiedCells)
            {
                Gizmos.DrawWireCube(occupiedCell.pos + part.GetGridPosition(), Vector3.one);
            }
        }

        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(nearestCenter, Vector3.one);
    }
}