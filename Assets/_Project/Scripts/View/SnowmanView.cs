using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using TMPro;
using UnityEngine;
using VContainer;
using XmasNostr.ViewModel;

namespace XmasNostr.View;

/// <summary>解説役の雪だるま。しゃべっている間は体を弾ませ、手を振る。</summary>
public sealed class SnowmanView : MonoBehaviour
{
    [SerializeField] internal Transform body, head, leftArm, rightArm, bubble;
    [SerializeField] internal MeshFilter bubbleBoard;
    [SerializeField] internal TextMeshPro speech;
    [SerializeField] internal float bubbleWidth = 4.3f;

    CancellationTokenSource typing;
    float talk, poke, bubbleScale;
    Quaternion leftRest, rightRest;
    Sfx sfx;

    [Inject]
    public void Construct(SnowmanGuideViewModel vm, Sfx soundEffects)
    {
        sfx = soundEffects;
        leftRest = leftArm.localRotation;
        rightRest = rightArm.localRotation;
        speech.font = Fonts.Main;
        vm.Speech.Subscribe(Say).AddTo(this);
    }

    public void Poke()
    {
        poke = 1;
        sfx.Bell();
    }

    void Say(string text)
    {
        typing?.Cancel();
        typing?.Dispose();
        typing = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
        TypeAsync(text, typing.Token).Forget();
    }

    async UniTaskVoid TypeAsync(string text, CancellationToken ct)
    {
        speech.text = text;
        speech.maxVisibleCharacters = 0;
        var width = bubbleWidth - 0.5f;
        var size = speech.GetPreferredValues(text, width, 1000);
        var height = size.y + 0.42f;
        speech.rectTransform.sizeDelta = new Vector2(width, size.y + 0.05f);
        speech.rectTransform.localPosition = new Vector3(0, height * 0.5f, -0.07f);
        bubbleBoard.sharedMesh = MeshFactory.Board(bubbleWidth, height, 0.1f, 0.24f, bubbleBoard.sharedMesh);
        bubbleBoard.transform.localPosition = new Vector3(0, height * 0.5f, 0);
        bubbleScale = 0.82f;
        for (var i = 0; i <= text.Length; i++)
        {
            speech.maxVisibleCharacters = i;
            talk = 1;
            await UniTask.Delay(TimeSpan.FromMilliseconds(32), cancellationToken: ct);
        }
        speech.maxVisibleCharacters = int.MaxValue;
    }

    void Update()
    {
        var dt = Time.deltaTime;
        var time = Time.time;
        talk = Mathf.MoveTowards(talk, 0, dt * 2.5f);
        poke = Mathf.MoveTowards(poke, 0, dt * 1.6f);
        var beat = Mathf.Abs(Mathf.Sin(time * 7));
        var hop = Mathf.Sin(poke * Mathf.PI) * 0.5f;
        var squash = 1 + Mathf.Sin(time * 2) * 0.012f - talk * beat * 0.03f + hop * 0.1f;
        body.localPosition = new Vector3(0, hop, 0);
        body.localScale = new Vector3(1 / Mathf.Sqrt(squash), squash, 1 / Mathf.Sqrt(squash));
        head.localRotation = Quaternion.Euler(-talk * beat * 5, Mathf.Sin(time * 0.6f) * 9, Mathf.Sin(time * 1.3f) * 4);
        rightArm.localRotation = Quaternion.Euler(0, 0, talk * Mathf.Sin(time * 9) * 18 + poke * 30) * rightRest;
        leftArm.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(time * 1.4f) * 5 - poke * 30) * leftRest;
        bubbleScale = Mathf.Lerp(bubbleScale, 1, 1 - Mathf.Exp(-11 * dt));
        bubble.localScale = Vector3.one * bubbleScale;
    }

    void OnDestroy()
    {
        typing?.Cancel();
        typing?.Dispose();
    }
}