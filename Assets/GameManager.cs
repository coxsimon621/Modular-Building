using UnityEngine;

public class GameManager : MonoBehaviour
{
    public Camera cam;
    public GameObject test;
    public GameObject startingPartPref;
    public GameObject placePartPref;
    Part placePart;
    Vector3 hitpt = Vector3.zero;
    Vector3 nearestCenter = Vector3.zero;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Part testx = GameObject.Instantiate(test).GetComponent<Part>();
        testx.SetGridPosition(new Vector3Int(2,0,0));

        Part startingPart = GameObject.Instantiate(startingPartPref).GetComponent<Part>();
        startingPart.SetGridPosition(Vector3Int.zero);

        placePart = GameObject.Instantiate(placePartPref).GetComponent<Part>();
        placePart.SetGridPosition(Vector3Int.zero);
        placePart.GetComponent<Collider>().enabled = false;
    }

    // Update is called once per frame
    void Update()
    {
        MovePlacePart();
        ListenToInput();
    }

    void MovePlacePart()
    {
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit, 100))
        {
            Part collidedPart = hit.transform.gameObject.GetComponent<Part>();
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
    }

    public static Vector3Int NearestGridCenter(Vector3 inPos, Part p)
    {
        Vector3Int closest = p.GetGridPosition();
        float closestDist = float.MaxValue;
        foreach(Vector3Int occupiedCell in p.occupiedCells)
        {
            Vector3Int tempGridCell = occupiedCell + p.GetGridPosition();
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
        Gizmos.color = Color.red;
        Gizmos.DrawLine(hitpt, nearestCenter);
        Gizmos.DrawWireCube(nearestCenter, Vector3.one);
        Gizmos.color = Color.blue;
        foreach(Vector3Int occupiedCell in placePart.occupiedCells)
        {
            Gizmos.DrawWireCube(occupiedCell + placePart.GetGridPosition(), Vector3.one);
        }
    }
}
