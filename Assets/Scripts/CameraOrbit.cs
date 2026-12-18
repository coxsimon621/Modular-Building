using UnityEngine;

/*
* Rotates the camera around the origin when the middle mouse button is held down based on the mouse position.
* Moves the camera towards and away from the origin based on the scroll wheel position.
*/ 
public class CameraOrbit : MonoBehaviour
{
    public Vector3 center;
    public float distance;

    public float sensitivity;
    public float minVerticalAngle;
    public float maxVerticalAngle;

    public float minDistance;
    public float maxDistance;

    float yaw;
    float pitch;

    void Start()
    {
        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = angles.x;
    }

    void Update()
    {
        if (Input.GetMouseButton(2)) //middle mouse button
        {
            yaw += Input.GetAxis("Mouse X") * sensitivity;
            pitch -= Input.GetAxis("Mouse Y") * sensitivity;
            pitch = Mathf.Clamp(pitch, minVerticalAngle, maxVerticalAngle);
        }
        distance = Mathf.Clamp(distance + Input.mouseScrollDelta.y, minDistance, maxDistance);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 offset = rotation * new Vector3(0f, 0f, -distance);

        transform.position = center + offset;
        transform.LookAt(center);
    }
}
