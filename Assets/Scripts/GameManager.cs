using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
// Aliases so that stray IDE-added usings (System.Net.Mime, System.Diagnostics...) can't cause ambiguity
using Image = UnityEngine.UI.Image;
using Debug = UnityEngine.Debug;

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
    [Tooltip("Optional. The old dropdown. If assigned, its Canvas is used for the new UI and the dropdown is hidden.")]
    public TMP_Dropdown partSelector;
    List<Part> partsCatalogue = new List<Part>();
    List<IncompatabilityPoint> incompatabilityPoints = new List<IncompatabilityPoint>();
    public List<string> partFolderNames = new List<string>();

    // Tooltip UI (assign in inspector): a panel RectTransform containing a TMP_Text label.
    public RectTransform tooltip;
    public TMP_Text tooltipLabel;
    public Vector2 tooltipOffset = new Vector2(16, -16);
    bool placePartValid = true;

    // Press F2 to toggle the debug gizmos drawn in OnDrawGizmos
    public bool showGizmos = true;

    // Part selector: scrollable cards with live model previews, built at runtime in the top right
    Canvas uiCanvas;
    int selectedPartIndex = 0;
    List<Image> cardBackgrounds = new List<Image>();
    List<Outline> cardOutlines = new List<Outline>();
    List<RawImage> cardPreviews = new List<RawImage>();
    List<RenderTexture> previewTextures = new List<RenderTexture>();
    static readonly Color CardNormal = new Color(0.13f, 0.13f, 0.16f, 0.9f);
    static readonly Color CardSelected = new Color(0.2f, 0.3f, 0.5f, 0.95f);

    // Appearance of the placement preview and of the part that right click would delete.
    // Both keep the model's own materials; tints are added as emission on top of them.
    [Range(0f, 1f)] public float previewOpacity = 0.5f;
    public Color invalidTint = new Color(0.9f, 0.1f, 0.1f); // added to the preview when placement is invalid
    public Color deleteTint = new Color(0.4f, 0.4f, 0.4f);  // whitish glow on the part under the cursor
    Part hoveredPart;

    // Controls help panel, built at runtime on the same canvas as the part selector.
    public Vector2 controlsHelpOffset = new Vector2(10, -10);
    const string controlsText =
        "<b>Controls</b>\n" +
        "<color=#FFD54A><b>Left click</b></color>  Place part\n" +
        "<color=#FFD54A><b>Right click</b></color>  Remove part under cursor\n" +
        "<color=#FFD54A><b>Q</b></color>  Rotate (Z axis)\n" +
        "<color=#FFD54A><b>E</b></color>  Rotate (X axis)\n" +
        "<color=#FFD54A><b>Part list</b></color> (top right)  Click to choose, scroll to browse\n" +
        "<color=#FFD54A><b>Middle mouse + drag</b></color>  Orbit camera\n" +
        "<color=#FFD54A><b>Scroll</b></color>  Zoom\n" +
        "<color=#FFD54A><b>F2</b></color>  Toggle debug gizmos";

    /**
    * Place first part and populate part selector with parts from project folder.
    **/
    void Start()
    {
        InitStartingPart();
        ReadParts();
        InitPartSelector();
        NewPlacePart(selectedPartIndex);
        InitTooltip();
        InitControlsHelp();
    }

    // Build a small always-visible panel in the top left listing the controls
    void InitControlsHelp()
    {
        Canvas canvas = GetUICanvas();
        if (canvas == null)
        {
            Debug.LogWarning("GameManager: no Canvas found, controls help not created.");
            return;
        }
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

    // The canvas all runtime-built UI is attached to: the old dropdown's canvas if assigned, otherwise any canvas in the scene
    Canvas GetUICanvas()
    {
        if (uiCanvas != null) return uiCanvas;
        Canvas c = partSelector != null ? partSelector.GetComponentInParent<Canvas>() : null;
#if UNITY_2022_2_OR_NEWER
        if (c == null) c = FindAnyObjectByType<Canvas>();
#else
        if (c == null) c = FindObjectOfType<Canvas>();
#endif
        if (c != null) uiCanvas = c.rootCanvas;
        return uiCanvas;
    }

    // Build a scrollable list of cards (model preview + name) in the top right, then render the previews
    void InitPartSelector()
    {
        Canvas canvas = GetUICanvas();
        if (partSelector != null) partSelector.gameObject.SetActive(false); // replaced by the card list
        if (canvas == null || partsCatalogue.Count == 0)
        {
            Debug.LogWarning("GameManager: no Canvas or no parts found, part selector not created.");
            return;
        }

        const float panelWidth = 150f, headerHeight = 28f, margin = 10f, inset = 6f;
        const float cardHeight = 144f, cardSpacing = 8f, contentPad = 4f, previewSize = 110f;
        int count = partsCatalogue.Count;

        // Tall enough for every card, but never taller than the screen
        float contentHeight = count * cardHeight + (count - 1) * cardSpacing + contentPad * 2f;
        float canvasHeight = Screen.height / canvas.scaleFactor;
        float panelHeight = Mathf.Min(contentHeight + headerHeight + inset * 2f, canvasHeight - margin * 2f);

        // Panel (also the ScrollRect, so scrolling anywhere over it works)
        GameObject panel = new GameObject("PartSelector", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        panel.transform.SetParent(canvas.transform, false);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(1, 1);
        panelRect.pivot = new Vector2(1, 1);
        panelRect.anchoredPosition = new Vector2(-margin, -margin);
        panelRect.sizeDelta = new Vector2(panelWidth, panelHeight);
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        // Header
        GameObject header = new GameObject("Header", typeof(RectTransform));
        header.transform.SetParent(panel.transform, false);
        TextMeshProUGUI headerLabel = header.AddComponent<TextMeshProUGUI>();
        headerLabel.text = "<b>Parts</b>";
        headerLabel.fontSize = 18;
        headerLabel.alignment = TextAlignmentOptions.Center;
        headerLabel.color = Color.white;
        headerLabel.raycastTarget = false;
        RectTransform headerRect = header.GetComponent<RectTransform>();
        headerRect.anchorMin = new Vector2(0, 1);
        headerRect.anchorMax = new Vector2(1, 1);
        headerRect.pivot = new Vector2(0.5f, 1);
        headerRect.anchoredPosition = new Vector2(0, -inset);
        headerRect.sizeDelta = new Vector2(0, headerHeight);

        // Viewport (clips the cards) and content (the stack of cards)
        GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(panel.transform, false);
        RectTransform viewportRect = viewport.GetComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = new Vector2(inset, inset);
        viewportRect.offsetMax = new Vector2(-inset, -(headerHeight + inset));

        GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRect = content.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0, 1);
        contentRect.anchorMax = new Vector2(1, 1);
        contentRect.pivot = new Vector2(0.5f, 1);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = Vector2.zero;
        VerticalLayoutGroup layout = content.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset((int)contentPad, (int)contentPad, (int)contentPad, (int)contentPad);
        layout.spacing = cardSpacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = panel.GetComponent<ScrollRect>();
        scroll.viewport = viewportRect;
        scroll.content = contentRect;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        // One card per part
        for (int i = 0; i < count; i++)
        {
            int index = i; // captured by the click handler
            GameObject card = new GameObject("Card_" + partsCatalogue[i].name,
                typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(Outline));
            card.transform.SetParent(content.transform, false);
            card.GetComponent<LayoutElement>().preferredHeight = cardHeight;

            Image bg = card.GetComponent<Image>();
            Button button = card.GetComponent<Button>();
            button.targetGraphic = bg;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => SelectPart(index));

            Outline outline = card.GetComponent<Outline>();
            outline.effectColor = new Color(1f, 0.84f, 0.3f, 1f);
            outline.effectDistance = new Vector2(2f, -2f);

            GameObject previewObj = new GameObject("Preview", typeof(RectTransform), typeof(RawImage));
            previewObj.transform.SetParent(card.transform, false);
            RawImage preview = previewObj.GetComponent<RawImage>();
            preview.color = new Color(0.2f, 0.2f, 0.24f, 1f); // placeholder until the preview is rendered
            preview.raycastTarget = false;
            RectTransform previewRect = previewObj.GetComponent<RectTransform>();
            previewRect.anchorMin = previewRect.anchorMax = new Vector2(0.5f, 1f);
            previewRect.pivot = new Vector2(0.5f, 1f);
            previewRect.anchoredPosition = new Vector2(0, -6);
            previewRect.sizeDelta = new Vector2(previewSize, previewSize);

            GameObject labelObj = new GameObject("Name", typeof(RectTransform));
            labelObj.transform.SetParent(card.transform, false);
            TextMeshProUGUI label = labelObj.AddComponent<TextMeshProUGUI>();
            label.text = partsCatalogue[i].name;
            label.fontSize = 14;
            label.enableAutoSizing = true;
            label.fontSizeMin = 9;
            label.fontSizeMax = 14;
            label.alignment = TextAlignmentOptions.Center;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.color = Color.white;
            label.raycastTarget = false;
            RectTransform labelRect = labelObj.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0, 0);
            labelRect.anchorMax = new Vector2(1, 0);
            labelRect.pivot = new Vector2(0.5f, 0);
            labelRect.anchoredPosition = new Vector2(0, 4);
            labelRect.sizeDelta = new Vector2(-8, 22);

            cardBackgrounds.Add(bg);
            cardOutlines.Add(outline);
            cardPreviews.Add(preview);
        }

        RefreshCardHighlight();
        StartCoroutine(RenderPartPreviews());
    }

    // Choose which part is being placed (called when a card is clicked)
    void SelectPart(int index)
    {
        if (index == selectedPartIndex) return;
        selectedPartIndex = index;
        RefreshCardHighlight();
        NewPlacePart(index);
    }

    // Highlight the selected card
    void RefreshCardHighlight()
    {
        for (int i = 0; i < cardBackgrounds.Count; i++)
        {
            bool selected = i == selectedPartIndex;
            cardBackgrounds[i].color = selected ? CardSelected : CardNormal;
            cardOutlines[i].enabled = selected;
        }
    }

    // Render each part's model once into a RenderTexture, using a temporary camera that is parked far
    // away from the scene. One part per frame; the card shows its preview as soon as it is ready.
    System.Collections.IEnumerator RenderPartPreviews()
    {
        Vector3 previewOrigin = new Vector3(0f, 5000f, 0f);
        GameObject camObj = new GameObject("PartPreviewCamera");
        Camera previewCam = camObj.AddComponent<Camera>();
        previewCam.enabled = false;
        previewCam.clearFlags = CameraClearFlags.SolidColor;
        previewCam.backgroundColor = new Color(0.16f, 0.17f, 0.2f, 1f);
        previewCam.fieldOfView = 30f;
        previewCam.nearClipPlane = 0.05f;
        previewCam.farClipPlane = 200f;

        for (int i = 0; i < partsCatalogue.Count; i++)
        {
            GameObject instance = Instantiate(partsCatalogue[i].gameObject, previewOrigin, Quaternion.identity);
            foreach (Collider c in instance.GetComponentsInChildren<Collider>()) c.enabled = false;

            // Back the camera off until the model's bounding sphere fits in view, looking from a corner
            Bounds b = GetRenderBounds(instance);
            float distance = b.extents.magnitude / Mathf.Sin(previewCam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.1f;
            previewCam.transform.position = b.center + new Vector3(1f, 0.8f, -1f).normalized * distance;
            previewCam.transform.LookAt(b.center);

            RenderTexture rt = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            previewTextures.Add(rt);
            previewCam.targetTexture = rt;

            previewCam.enabled = true;
            yield return new WaitForEndOfFrame(); // the camera has now rendered this frame
            previewCam.enabled = false;

            instance.SetActive(false);
            Destroy(instance);
            cardPreviews[i].texture = rt;
            cardPreviews[i].color = Color.white;
        }
        Destroy(camObj);
    }

    // World-space bounds of everything rendered by obj
    static Bounds GetRenderBounds(GameObject obj)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(obj.transform.position, Vector3.one);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    void OnDestroy()
    {
        foreach (RenderTexture rt in previewTextures)
        {
            if (rt == null) continue;
            rt.Release();
            Destroy(rt);
        }
    }

    // Move, rotate, place, or remove part based on user input. Write any necessary errors to incompatabilityPoints.
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F2)) showGizmos = !showGizmos;
        incompatabilityPoints.Clear();
        MovePlacePart();
        ListenForRotate();
        ListenForPlace();
        ListenForRemove();
        UpdatePlacePartAppearance();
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

    // Give the placed part under the cursor a white tint so it's clear what right click will delete
    void UpdateHoverHighlight()
    {
        Part target = GetHoveredPart();
        if (target != hoveredPart)
        {
            if (hoveredPart != null) hoveredPart.ClearMaterialOverride();
            hoveredPart = target;
        }
        if (hoveredPart != null) hoveredPart.SetMaterialOverride(deleteTint, 1f);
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

    //Add incompatability points to any part that is not properly connected
    void CheckStructureConnection()
    {
        foreach (Part part in parts)
        {
            ValidPartLocation(part); //don't do anything with result, incompatability points will be added
        }
    }

    // Show the part being placed as a half-transparent copy of its normal model, tinted red if the location is invalid
    void UpdatePlacePartAppearance()
    {
        if (placePart.GetPlaced()) return;
        placePartValid = ValidPartLocation(placePart);
        placePart.SetMaterialOverride(placePartValid ? Color.black : invalidTint, previewOpacity);
    }

    // Add the current part to the list of all parts and create a new part to be moved/placed
    void FinalizePlacement()
    {
        placePart.SetPlaced(true, MatchingSurfaces(placePart));
        parts.Add(placePart);
        NewPlacePart(selectedPartIndex);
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
        if (!showGizmos || placePart == null) return;

        foreach (PartCell occupiedCell in placePart.occupiedCells)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireCube(occupiedCell.pos + placePart.GetGridPosition(), Vector3.one);
            foreach (KeyValuePair<Vector3Int, Surface> surface in occupiedCell.surfaces)
            {
                if (surface.Value.type == SurfaceType.Closed) continue;
                if (surface.Value.type == SurfaceType.Flat) Gizmos.color = new Color(1.0f, 0.5f, 0.0f, 1.0f);
                if (surface.Value.type == SurfaceType.Center) Gizmos.color = new Color(1.0f, 0.0f, 1.0f, 1.0f);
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