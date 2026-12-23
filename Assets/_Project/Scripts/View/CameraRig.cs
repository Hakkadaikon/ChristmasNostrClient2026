using UnityEngine;
using UnityEngine.InputSystem;

namespace XmasNostr.View;

/// <summary>マウスの位置に合わせて視点をわずかに動かし、雪と看板の奥行きを感じさせる。</summary>
public sealed class CameraRig : MonoBehaviour
{
    [SerializeField] internal Vector3 target = new(0, 3.55f, 0);
    [SerializeField] internal Vector2 range = new(0.9f, 0.4f);

    Vector3 home, offset;

    void Awake() => home = transform.position;

    void LateUpdate()
    {
        var aim = Vector3.zero;
        if (Mouse.current is { } mouse && Application.isFocused)
        {
            var p = mouse.position.ReadValue();
            aim.x = (Mathf.Clamp01(p.x / Screen.width) - 0.5f) * 2 * range.x;
            aim.y = (Mathf.Clamp01(p.y / Screen.height) - 0.5f) * 2 * range.y;
        }
        aim.x += Mathf.Sin(Time.time * 0.21f) * 0.12f;
        offset = Vector3.Lerp(offset, aim, 1 - Mathf.Exp(-2.5f * Time.deltaTime));
        transform.position = home + offset;
        transform.LookAt(target);
    }
}