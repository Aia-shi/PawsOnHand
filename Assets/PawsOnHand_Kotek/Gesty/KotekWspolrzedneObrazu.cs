using UnityEngine;

public static class KotekWspolrzedneObrazu
{
    private static Camera KameraUI(BunnyHandTracking tracking)
    {
        if (tracking == null || tracking.ImageCanvas == null)
            return null;

        return tracking.ImageCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : tracking.ImageCanvas.worldCamera;
    }

    private static bool MaPoprawnyRect(RectTransform rectTransform, out Rect rect)
    {
        rect = default;
        if (rectTransform == null)
            return false;

        rect = rectTransform.rect;
        return Mathf.Abs(rect.width) > 0.0001f && Mathf.Abs(rect.height) > 0.0001f;
    }

    public static Vector2 NaEkran(BunnyHandTracking tracking, Vector2 point)
    {
        if (tracking == null || !MaPoprawnyRect(tracking.ImageRect, out Rect r))
            return Vector2.zero;

        Vector3 world = tracking.ImageRect.TransformPoint(
            new Vector3(r.xMin + point.x * r.width, r.yMax - point.y * r.height, 0f));
        return RectTransformUtility.WorldToScreenPoint(KameraUI(tracking), world);
    }

    public static Vector2 DoObrazu(BunnyHandTracking tracking, Vector2 screen)
    {
        if (tracking == null || !MaPoprawnyRect(tracking.ImageRect, out Rect r))
            return Vector2.zero;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            tracking.ImageRect, screen, KameraUI(tracking), out var local);
        return new Vector2((local.x - r.xMin) / r.width, (r.yMax - local.y) / r.height);
    }

    public static Rect ObszarKotka(BunnyHandTracking tracking, KotekAnimacje cat)
    {
        if (tracking == null || cat == null || tracking.TargetCamera == null
            || !MaPoprawnyRect(tracking.ImageRect, out _))
            return Rect.zero;

        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        bool trafiono = false;

        foreach (var renderer in cat.GetComponentsInChildren<Renderer>())
        {
            if (renderer == null)
                continue;

            Bounds b = renderer.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 point = b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector2 image = DoObrazu(tracking, tracking.TargetCamera.WorldToScreenPoint(point));
                if (float.IsNaN(image.x) || float.IsNaN(image.y)
                    || float.IsInfinity(image.x) || float.IsInfinity(image.y))
                    continue;

                min = Vector2.Min(min, image);
                max = Vector2.Max(max, image);
                trafiono = true;
            }
        }

        return trafiono ? Rect.MinMaxRect(min.x, min.y, max.x, max.y) : Rect.zero;
    }
}
