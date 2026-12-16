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
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Part startingPart = GameObject.Instantiate(startingPartPref).GetComponent<Part>();
        startingPart.Init();
        startingPart.SetGridPosition(Vector3Int.zero);
        parts.Add(startingPart);
        startingPart.gm = this;
        startingPart.SetPlaced(true);

        ReadParts();
        InitPartSelector();

        NewPlacePart(partSelector.value);
    }

    void ReadParts() {
        Part[] files = Resources.LoadAll<Part>("Parts");
        foreach (Part file in files) partsCatalogue.Add((Part)file);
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
        MovePlacePart();
        ListenToInput();
        SetPlacePartHolograph();
    }

    void SetPlacePartHolograph()
    {
        if (placePart.GetPlaced()) return;
        if (PartCanBePlaced()) placePart.SetHolograph(holographBlue);
        else placePart.SetHolograph(holographRed);
    }

    void FinalizePlacement()
    {
        placePart.SetPlaced(true);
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
        placePart.gm = this;
        placePart.SetPlaced(false);
    }

    bool PartCanBePlaced()
    {
        return !PartOverlapsOthers() && PartSurfacesMatch();
    }

    bool PartSurfacesMatch() {
        foreach(PartCell placeCell in placePart.occupiedCells)
        {
            foreach(KeyValuePair<Vector3Int,SurfaceType> surface in placeCell.surfaces)
            {
                foreach(Part part in parts)
                {
                    foreach(PartCell existingCell in part.occupiedCells)
                    {
                        //Debug.Log((placeCell.pos + placePart.GetGridPosition() + surface.Key) + ", " + (existingCell.pos + part.GetGridPosition()));
                        if ((placeCell.pos + placePart.GetGridPosition() + surface.Key).Equals(existingCell.pos + part.GetGridPosition())) {
                            //touching surfaces
                            //Debug.Log("Touching surfaces: " + surface.Value + ", " + existingCell.surfaces[surface.Key * -1]);
                            if(!Part.CanSurfacesConnect(surface.Value,existingCell.surfaces[surface.Key * -1])) return false;
                        }
                    }
                }
            }
        }
        return true;
    }

    bool PartOverlapsOthers() {
        foreach(PartCell placeCell in placePart.occupiedCells)
        {
            foreach(Part part in parts)
            {
                foreach(PartCell existingCell in part.occupiedCells)
                {
                    if ((placeCell.pos + placePart.GetGridPosition()).Equals(existingCell.pos + part.GetGridPosition())) return true;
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
            placePart.SetGridPosition(nearestGridCenter + centerToHitSimplified);
            nearestCenter = nearestGridCenter;
            hitpt = hit.point;
        }
    }

    void ListenToInput()
    {
        if (Input.GetKeyDown(KeyCode.Q))
        {
            placePart.Rotate(true);
        }
        if (Input.GetKeyDown(KeyCode.E))
        {
            placePart.Rotate(false);
        }
        if(!UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) {
            if (Input.GetMouseButtonDown(0) && PartCanBePlaced())
            {
                FinalizePlacement();
            }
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
            foreach(KeyValuePair<Vector3Int,SurfaceType> surface in occupiedCell.surfaces) {
                if (surface.Value == SurfaceType.Closed) continue;
                if (surface.Value == SurfaceType.Flat) Gizmos.color = Color.orange;
                if (surface.Value == SurfaceType.Center) Gizmos.color = Color.purple;
                if (surface.Value == SurfaceType.All) Gizmos.color = Color.red;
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
        Gizmos.DrawLine(hitpt, nearestCenter);
        Gizmos.DrawWireCube(nearestCenter, Vector3.one);
        
    }
}
