using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TMPro;

public class GameManager : MonoBehaviour
{
    public Camera cam;
    public GameObject startingPartPref;
    Part placePart;
    Vector3 hitpt = Vector3.zero;
    Vector3 nearestCenter = Vector3.zero;
    List<Part> parts = new List<Part>();
    public Material holographBlue;
    public Material holographRed;
    public TMP_Dropdown partSelector;
    List<Part> partsCatalogue = new List<Part>();
    List<IncompatabilityPoint> incompatabilityPoints = new List<IncompatabilityPoint>();
    public List<string> partFolderNames = new List<string>();
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Part startingPart = GameObject.Instantiate(startingPartPref).GetComponent<Part>();
        startingPart.Init();
        startingPart.SetGridPosition(Vector3Int.zero);
        parts.Add(startingPart);
        startingPart.SetPlaced(true,new List<Surface>());

        ReadParts();
        InitPartSelector();

        NewPlacePart(partSelector.value);
    }

    void ReadParts() {
        foreach(string folderName in partFolderNames) {
            GameObject[] files = Resources.LoadAll<GameObject>("Parts/" + folderName);
            partsCatalogue.Add(files[0].GetComponent<Part>());
            for(int i = 1; i < files.Length; i++) {
                partsCatalogue[partsCatalogue.Count-1].shapeVariants.Add(files[i]);
            }
        }
    }

    void InitPartSelector()
    {
        foreach(Part p in partsCatalogue) {
            partSelector.options.Add(new TMP_Dropdown.OptionData(p.name));
        }
        partSelector.value = 0;
        partSelector.onValueChanged.AddListener(NewPlacePart);
        partSelector.RefreshShownValue();
    }

    // Update is called once per frame
    void Update()
    {
        incompatabilityPoints.Clear();
        MovePlacePart();
        ListenForRotate();
        ListenForPlace();
        ListenForRemove();
        SetPlacePartHolograph();
        CheckStructureConnection();
    }

    void CheckStructureConnection() {
        foreach(Part part in parts) {
            ValidPartLocation(part); //don't do anything with result, incompatability points will be added
        }
    }

    void SetPlacePartHolograph()
    {
        if (placePart.GetPlaced()) return;
        if (ValidPartLocation(placePart)) placePart.SetHolograph(holographBlue);
        else placePart.SetHolograph(holographRed);
    }

    void FinalizePlacement()
    {
        placePart.SetPlaced(true,MatchingSurfaces(placePart));
        parts.Add(placePart);
        NewPlacePart(partSelector.value);
    }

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

    bool ValidPartLocation(Part exclude)
    {
        return !PartOverlapsOthers(exclude) && MatchingSurfaces(exclude).Count > 0;
    }

    List<Surface> MatchingSurfaces(Part exclude) {
        List<Surface> connectionAccumulator = new List<Surface>();
        foreach(PartCell selectedCell in exclude.occupiedCells)
        {
            foreach(KeyValuePair<Vector3Int,Surface> surface in selectedCell.surfaces)
            {
                foreach(Part part in parts)
                {
                    if (part == exclude) continue;
                    foreach(PartCell existingCell in part.occupiedCells)
                    {
                        if ((selectedCell.pos + exclude.GetGridPosition() + surface.Key).Equals(existingCell.pos + part.GetGridPosition())) {
                            Surface other = existingCell.surfaces[surface.Key * -1];
                            if(Part.CanSurfacesConnect(surface.Value.type,other.type)) {
                                surface.Value.connectedSurface = other;
                                connectionAccumulator.Add(surface.Value);
                            } else {
                                surface.Value.connectedSurface = null;
                            }
                        }
                    }
                }
            }
        }
        if(connectionAccumulator.Count == 0) incompatabilityPoints.Add(new IncompatabilityPoint(exclude.GetGridPosition(),exclude.name + "Cannot connect to any adjacent surface."));
        return connectionAccumulator;
    }

    bool PartOverlapsOthers(Part exclude) {
        foreach(PartCell placeCell in exclude.occupiedCells)
        {
            foreach(Part part in parts)
            {
                if (part == exclude) continue;
                foreach(PartCell existingCell in part.occupiedCells)
                {
                    if ((placeCell.pos + placePart.GetGridPosition()).Equals(existingCell.pos + part.GetGridPosition())) {
                        incompatabilityPoints.Add(new IncompatabilityPoint(placePart.GetGridPosition() + placeCell.pos,"Parts overlap here."));
                        return true;
                    }
                }
            }
        }
        return false;
    }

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
            if(newPosition != placePart.GetGridPosition()) {
                placePart.SetGridPosition(nearestGridCenter + centerToHitSimplified);
                nearestCenter = nearestGridCenter;
            }
            hitpt = hit.point;
        }
    }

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

    void ListenForPlace() {
        if(!UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) {
            if (Input.GetMouseButtonDown(0) && ValidPartLocation(placePart))
            {
                FinalizePlacement();
            }
        }
    }

    void ListenForRemove() {
        if(!UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) {
            if (Input.GetMouseButtonDown(1))
            {
                RemoveSelectedPart();
            }
        }
    }

    void RemoveSelectedPart() {
        if(parts.Count <= 1) return;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit, 100))
        {
            Part collidedPart = hit.transform.gameObject.GetComponentInParent<Part>();
            if (collidedPart == null) return;
            foreach(Surface surface in collidedPart.connections) {
                surface.connectedSurface.connectedSurface = null;
                surface.connectedSurface.part.connections.Remove(surface.connectedSurface);
                surface.connectedSurface.part.UpdateShape();
            }
            parts.Remove(collidedPart);
            Destroy(collidedPart.gameObject);
        }
    }

    public static Vector3Int NearestGridCenter(Vector3 inPos, Part p)
    {
        Vector3Int closest = p.GetGridPosition();
        float closestDist = float.MaxValue;
        foreach(PartCell occupiedCell in p.occupiedCells)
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

    public static Vector3Int SimplifyDirection(Vector3 dir)
    {
        if(Mathf.Abs(dir.x) > Mathf.Abs(dir.y) && Mathf.Abs(dir.x) > Mathf.Abs(dir.z))
        {
            return (int)Mathf.Sign(dir.x) * Vector3Int.right;
        } else if (Mathf.Abs(dir.y) > Mathf.Abs(dir.x) && Mathf.Abs(dir.y) > Mathf.Abs(dir.z))
        {
            return (int)Mathf.Sign(dir.y) * Vector3Int.up;
        } else
        {
            return (int)Mathf.Sign(dir.z) * Vector3Int.forward;
        }
    }

    private void OnDrawGizmos()
    {
        if (placePart == null) return;
        
        foreach(PartCell occupiedCell in placePart.occupiedCells)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireCube(occupiedCell.pos + placePart.GetGridPosition(), Vector3.one);
            foreach(KeyValuePair<Vector3Int,Surface> surface in occupiedCell.surfaces) {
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

        Gizmos.color = Color.black;
        foreach(IncompatabilityPoint point in incompatabilityPoints) {
            Gizmos.DrawSphere(point.position,0.4f);
        }

        Gizmos.color = Color.red;
        Gizmos.DrawLine(hitpt, nearestCenter);
        Gizmos.DrawWireCube(nearestCenter, Vector3.one);
        
    }
}
