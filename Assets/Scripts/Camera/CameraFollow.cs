using UnityEngine;

// Kamerayı karakterin arkasından takip ettirir
public class CameraFollow : MonoBehaviour
{
    public Vector3 offset      = new Vector3(0f, 4.5f, -9f);
    public float   smoothSpeed = 6f;

    Transform _target;

    void Start()
    {
        var p = GameObject.FindWithTag("Player");
        if (p != null) _target = p.transform;
    }

    void LateUpdate()
    {
        if (_target == null) return;
        Vector3 desired = _target.position + offset;
        transform.position = Vector3.Lerp(transform.position, desired, Time.deltaTime * smoothSpeed);
        transform.LookAt(_target.position + Vector3.up * 1.2f);
    }
}
