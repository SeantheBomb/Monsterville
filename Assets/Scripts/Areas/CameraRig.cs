using UnityEngine;

//Small helpers for the main camera while it follows the player:
//  - while a throw is being aimed, the camera pulls back and slides so the whole flight path is on screen
//  - in areas marked "clamp camera to backdrop", it never shows the empty space past the backdrop's edges
//Everything is added on top of whatever the camera was doing and undone before the next frame, so it can't drift.
//Boss fights position the camera themselves, so this stays out of the way while one is running.
public class CameraRig : MonoBehaviour
{

    public float margin = 0.8f;
    public float maxExtraSize = 3.5f;
    public float smoothing = 9f;

    Camera cam;
    CarryRigidbody carrier;
    float sizeDelta;
    Vector2 offset;
    bool applied;
    float baseSize;
    Vector3 baseLocal;

    private void Start()
    {
        cam = GetComponent<Camera>();
        carrier = GetComponentInParent<CarryRigidbody>();
    }

    private void LateUpdate()
    {
        if (cam == null)
            return;

        //undo last frame's changes so what we read is exactly what the follow code wants
        if (applied)
        {
            cam.orthographicSize = baseSize;
            transform.localPosition = baseLocal;
            applied = false;
        }
        if (BossFight.Running)
        {
            sizeDelta = 0f;
            offset = Vector2.zero;
            return;
        }
        baseSize = cam.orthographicSize;
        baseLocal = transform.localPosition;

        float wantedDelta = 0f;
        Vector2 wantedOffset = Vector2.zero;
        Vector2 center = transform.position;
        if (carrier != null && carrier.TryGetAimBounds(out Bounds arc))
        {
            float halfW = baseSize * cam.aspect, halfH = baseSize;
            float xMin = Mathf.Min(center.x - halfW, arc.min.x - margin), xMax = Mathf.Max(center.x + halfW, arc.max.x + margin);
            float yMin = Mathf.Min(center.y - halfH, arc.min.y - margin), yMax = Mathf.Max(center.y + halfH, arc.max.y + margin);
            float size = Mathf.Max((yMax - yMin) * 0.5f, (xMax - xMin) * 0.5f / cam.aspect);
            wantedDelta = Mathf.Clamp(size - baseSize, 0f, maxExtraSize);
            float newSize = baseSize + wantedDelta;
            //slide so the arc's top and the player stay inside, as far as the zoom allows
            Vector2 mid = new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
            wantedOffset = new Vector2(Mathf.Clamp(mid.x - center.x, -newSize * cam.aspect, newSize * cam.aspect), Mathf.Clamp(mid.y - center.y, -newSize, newSize));
        }
        float k = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);
        sizeDelta = Mathf.Lerp(sizeDelta, wantedDelta, k);
        offset = Vector2.Lerp(offset, wantedOffset, k);

        float finalSize = baseSize + sizeDelta;
        Vector3 position = transform.position + (Vector3)offset;

        AreaManager manager = AreaManager.Instance;
        if (manager != null && manager.Current != null && manager.Current.clampCameraToBackdrop)
        {
            Transform backdrop = manager.Current.transform.Find("Backdrop");
            SpriteRenderer sr = backdrop != null ? backdrop.GetComponent<SpriteRenderer>() : null;
            if (sr != null)
            {
                Bounds b = sr.bounds;
                float hw = finalSize * cam.aspect;
                position.x = b.size.x <= hw * 2f ? b.center.x : Mathf.Clamp(position.x, b.min.x + hw, b.max.x - hw);
                position.y = b.size.y <= finalSize * 2f ? b.center.y : Mathf.Clamp(position.y, b.min.y + finalSize, b.max.y - finalSize);
            }
        }

        if (Mathf.Abs(sizeDelta) > 0.0005f || offset.sqrMagnitude > 0.000001f || position != transform.position)
        {
            cam.orthographicSize = finalSize;
            transform.position = position;
            applied = true;
        }
    }

}
