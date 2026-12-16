using UnityEngine;

public sealed class BubbleVrHarborBoat : MonoBehaviour
{
    [SerializeField] float phase;
    Vector3 berth;
    Quaternion heading;

    void Awake()
    {
        berth = transform.localPosition;
        heading = transform.localRotation;
    }

    void Update()
    {
        float wave = Time.unscaledTime * .65f + phase;
        transform.localPosition = berth + new Vector3(Mathf.Sin(wave * .7f) * .15f, Mathf.Sin(wave) * .12f, 0);
        transform.localRotation = heading * Quaternion.Euler(Mathf.Sin(wave) * 2f, 0, Mathf.Cos(wave) * 2.5f);
    }
}
