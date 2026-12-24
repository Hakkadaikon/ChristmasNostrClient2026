using System;
using Cysharp.Threading.Tasks;
using R3;
using TMPro;
using UnityEngine;
using XmasNostr.ViewModel;

namespace XmasNostr.View;

/// <summary>投稿1件分の看板。内容は PostViewModel を購読して表示する。</summary>
public sealed class PostCard : MonoBehaviour
{
    public const float Width = 6.6f, Depth = 0.16f, TextWidth = 5.35f, TextTop = 0.47f, PaddingBottom = 0.17f;

    [SerializeField] internal MeshFilter board, snow;
    [SerializeField] internal Renderer ornament, avatar, avatarRing;
    [SerializeField] internal Transform ornamentRoot;
    [SerializeField] internal TextMeshPro author, time, relays, body;
    [SerializeField] internal BoxCollider box;
    [SerializeField] internal Rigidbody rigid;

    MaterialPropertyBlock block, avatarBlock;
    IDisposable subscription;
    int avatarRequest;
    float hover, shake;

    public PostViewModel Post { get; private set; }
    public float Height { get; private set; }
    /// <summary>レイアウト上の上端 (m)。目標値へ滑らかに追従する。</summary>
    public float Top { get; set; }
    public bool Hovered { get; set; }
    public bool IsFlying { get; private set; }
    public bool HasAvatar => avatar.gameObject.activeSelf;

    public void Bind(PostViewModel post, float height, TMP_FontAsset font, AvatarCache avatars)
    {
        Post = post;
        IsFlying = false;
        box.enabled = true;
        rigid.isKinematic = true;
        foreach (var t in (ReadOnlySpan<TextMeshPro>)[author, time, relays, body]) if (t.font != font) t.font = font;
        SetHeight(height);

        // 投稿者ごとに決まった色。アイコンが無い人はこの色のオーナメント、ある人は額縁の色になる
        var hue = Convert.ToInt32(post.PubKey[..4], 16) / 65535f;
        block ??= new MaterialPropertyBlock();
        block.SetColor("_BaseColor", Color.HSVToRGB(hue, 0.78f, 0.9f));
        ornament.SetPropertyBlock(block);
        avatarRing.SetPropertyBlock(block);

        subscription?.Dispose();
        var bag = new CompositeDisposable();
        post.AuthorName.Subscribe(author, static (x, label) => label.text = x).AddTo(bag);
        post.PictureUrl.Subscribe(x => LoadAvatarAsync(x, avatars).Forget()).AddTo(bag);
        post.Time.Subscribe(time, static (x, label) => label.text = x).AddTo(bag);
        post.Relays.Subscribe(relays, static (x, label) => label.text = x).AddTo(bag);
        subscription = bag;
        gameObject.SetActive(true);
    }

    async UniTaskVoid LoadAvatarAsync(string url, AvatarCache avatars)
    {
        var request = ++avatarRequest;
        ShowAvatar(null);
        if (url is null) return;
        var texture = await avatars.GetAsync(url);
        // 待っている間に別の投稿へ使い回されていたら、その人の顔として出さない
        if (this != null && request == avatarRequest) ShowAvatar(texture);
    }

    internal void ShowAvatar(Texture2D texture)
    {
        var show = texture != null;
        ornament.gameObject.SetActive(!show);
        avatar.gameObject.SetActive(show);
        avatarRing.gameObject.SetActive(show);
        if (!show) return;
        avatarBlock ??= new MaterialPropertyBlock();
        avatarBlock.SetTexture("_BaseMap", texture);
        avatar.SetPropertyBlock(avatarBlock);
    }

    public void SetHeight(float height)
    {
        body.text = Post.DisplayBody;
        Height = height;
        var seed = Convert.ToInt32(Post.Id[..4], 16);
        board.sharedMesh = MeshFactory.Board(Width, height, Depth, 0.13f, board.sharedMesh);
        snow.sharedMesh = MeshFactory.SnowCap(Width - 0.08f, Depth, 0.10f, seed % 97, snow.sharedMesh);
        snow.transform.localPosition = new Vector3(0, height * 0.5f - 0.012f, 0);
        box.size = new Vector3(Width, height, Depth + 0.1f);
        var top = height * 0.5f;
        var left = -Width * 0.5f + 1.0f;
        author.rectTransform.localPosition = new Vector3(left, top - 0.14f, -Depth * 0.5f - 0.006f);
        time.rectTransform.localPosition = new Vector3(Width * 0.5f - 0.22f, top - 0.14f, -Depth * 0.5f - 0.006f);
        relays.rectTransform.localPosition = new Vector3(left + 2.55f, top - 0.155f, -Depth * 0.5f - 0.006f);
        body.rectTransform.localPosition = new Vector3(left, top - TextTop, -Depth * 0.5f - 0.006f);
        body.rectTransform.sizeDelta = new Vector2(TextWidth, height - TextTop - PaddingBottom + 0.06f);
        ornamentRoot.localPosition = new Vector3(-Width * 0.5f + 0.5f, top - 0.46f, -Depth * 0.5f - 0.10f);
    }

    /// <summary>表示範囲からはみ出した分だけ、奥へ倒れて隠れる。</summary>
    public void Place(float regionTop, float regionBottom)
    {
        var bottom = Top - Height;
        var visible = Mathf.Clamp01((Mathf.Min(Top, regionTop) - Mathf.Max(bottom, regionBottom)) / Height);
        var angle = Mathf.Acos(visible);
        var overTop = Top > regionTop;
        var rotation = Quaternion.Euler((overTop ? angle : -angle) * Mathf.Rad2Deg, 0, 0);
        var edge = new Vector3(0, overTop ? bottom : Top, 0);
        hover = Mathf.Lerp(hover, Hovered ? 1 : 0, 1 - Mathf.Exp(-14 * Time.deltaTime));
        transform.localPosition = edge + rotation * new Vector3(0, (overTop ? 0.5f : -0.5f) * Height, 0) + Vector3.back * hover * 0.22f;
        shake *= Mathf.Exp(-3.5f * Time.deltaTime);
        transform.localRotation = rotation * Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 42 + Top * 2) * shake * 4);
        ornamentRoot.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 1.7f + Top) * 7);
    }

    /// <summary>近くを豪速球が通ったときに揺れる。強さは 0〜1。</summary>
    public void Shake(float strength) => shake = Mathf.Max(shake, strength);

    /// <summary>雪玉の勢いを受けて飛んでいく。</summary>
    /// <param name="sideways">雪玉の横向きの速さ (m/s)</param>
    public void Launch(Knockback knockback, float sideways, Vector3 hitPoint)
    {
        IsFlying = true;
        box.enabled = false; // 殴った人にぶつからないように、離れるまでは素通りさせる
        box.isTrigger = false;
        Hovered = false;
        rigid.isKinematic = false;
        rigid.linearVelocity = new Vector3(sideways * 0.35f, knockback.Up, knockback.Forward);
        var arm = transform.InverseTransformPoint(hitPoint);
        rigid.maxAngularVelocity = 60; // 既定の7では豪速球の回転が頭打ちになる
        rigid.angularVelocity = new Vector3(5f - arm.y * 3f, arm.x * 2.4f, -arm.x * 1.6f) * knockback.Spin;
    }

    /// <summary>殴った人から離れた。ここからは地面に当たる。</summary>
    public void LeaveRow() => box.enabled = true;

    public void Release()
    {
        subscription?.Dispose();
        subscription = null;
        avatarRequest++;
        if (!rigid.isKinematic)
        {
            rigid.linearVelocity = rigid.angularVelocity = Vector3.zero;
            rigid.isKinematic = true;
        }
        Hovered = false;
        hover = shake = 0;
        box.isTrigger = true;
        gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        subscription?.Dispose();
        Destroy(board.sharedMesh);
        Destroy(snow.sharedMesh);
    }
}