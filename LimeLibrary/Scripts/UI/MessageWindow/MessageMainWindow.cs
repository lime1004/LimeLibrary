using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LimeLibrary.UI.View;
using LimeLibrary.Utility;
using TMPro;
using UnityEngine;

namespace LimeLibrary.UI.MessageWindow {

public class MessageMainWindow : UISingleView {
  [Serializable]
  private class WindowVariant {
    public MessageWindowType Type;
    public GameObject Root;
    public TextMeshProUGUI Text;
    public RectTransform SpeakerAnchor;
    public RectTransform KeyWaitAnchor;
  }

  [SerializeField]
  private MessageWindowSettings _messageWindowSettings;
  [SerializeField]
  private List<WindowVariant> _windowVariants = new List<WindowVariant>();

  private CancellationTokenSource _cancellationTokenSource;
  private string _playingText = string.Empty;
  private bool _isShowingText;
  private int _textGeneration;
  private MessageWindowType _messageWindowType;
  private WindowVariant _activeVariant;

  public MessageWindowType MessageWindowType {
    get => _messageWindowType;
    set {
      _messageWindowType = value;
      ApplyVariant();
    }
  }

  public RectTransform SpeakerAnchor => _activeVariant?.SpeakerAnchor;
  public RectTransform KeyWaitAnchor => _activeVariant?.KeyWaitAnchor;

  protected override UniTask OnInitialize(CancellationToken cancellationToken) {
    ApplyVariant();

    return UniTask.CompletedTask;
  }

  public async UniTask<bool> ShowText(string text, CancellationToken cancellationToken, float durationMultiplier = 1.0f, UniTask waitBeforePlay = default) {
    var variantText = GetActiveText();
    if (variantText == null) {
      await waitBeforePlay;
      return false;
    }

    int generation = BeginText(text);
    using var mergedCancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _cancellationTokenSource.Token);

    variantText.text = string.Empty;
    variantText.maxVisibleCharacters = int.MaxValue;
    try {
      // 再生中の扱いにしてから待つので、待つ間も WaitText と SkipText が効く
      await waitBeforePlay;
      if (mergedCancellationTokenSource.IsCancellationRequested) return true;

      float secondsPerCharacter = _messageWindowSettings.ShowTextDurationEveryChar * durationMultiplier;
      variantText.text = text;
      if (secondsPerCharacter <= 0 || string.IsNullOrEmpty(text)) return false;

      variantText.maxVisibleCharacters = 0;
      variantText.ForceMeshUpdate(true);
      int characterCount = variantText.textInfo.characterCount;
      // NOTE: 親に Canvas がない場合などはメッシュを更新できないため、文字数が取れなければ本文の長さで送る
      if (characterCount == 0) characterCount = text.Length;
      float duration = secondsPerCharacter * characterCount;
      float startTime = Time.time;
      while (Time.time - startTime < duration) {
        if (await UniTask.NextFrame(mergedCancellationTokenSource.Token).SuppressCancellationThrow()) return true;

        float progress = Mathf.Clamp01((Time.time - startTime) / duration);
        variantText.maxVisibleCharacters = (int) (progress * characterCount);
      }
      return false;
    } finally {
      // 後続の再生要求やバリアント切り替えに追い越されていたら状態を戻さない
      if (generation == _textGeneration) {
        ReleaseCharacterLimit(variantText, mergedCancellationTokenSource.IsCancellationRequested);
        _isShowingText = false;
      }
    }
  }

  public async UniTask WaitText(CancellationToken cancellationToken) {
    await UniTask.WaitUntil(() => !_isShowingText, cancellationToken: cancellationToken);
  }

  public void SkipText() {
    if (!_isShowingText) return;

    var variantText = GetActiveText();
    if (variantText == null) return;

    _cancellationTokenSource?.Cancel();
    variantText.text = _playingText;
    variantText.maxVisibleCharacters = int.MaxValue;
  }

  private int BeginText(string text) {
    CancelAndDisposeTokenSource();
    _cancellationTokenSource = new CancellationTokenSource();
    _playingText = text;
    _isShowingText = true;
    return ++_textGeneration;
  }

  private void ReleaseCharacterLimit(TextMeshProUGUI text, bool canceled) {
    if (text == null || text.maxVisibleCharacters == int.MaxValue) return;

    // 中断時は表示済みのところまで本文に残してから、次の表示に備えて制限を外す
    int visible = text.maxVisibleCharacters;
    int characterCount = text.textInfo.characterCount;
    if (canceled && text.text == _playingText && (characterCount == 0 || visible < characterCount)) {
      int end = characterCount == 0 || visible <= 0 ? visible : text.textInfo.characterInfo[visible].index;
      text.text = text.text.Substring(0, Mathf.Clamp(end, 0, text.text.Length));
    }
    text.maxVisibleCharacters = int.MaxValue;
  }

  private void StopText(TextMeshProUGUI previousText) {
    if (_isShowingText) ReleaseCharacterLimit(previousText, true);
    CancelAndDisposeTokenSource();
    _textGeneration++;
    _isShowingText = false;
    _playingText = string.Empty;
  }

  private void CancelAndDisposeTokenSource() {
    if (_cancellationTokenSource == null) return;

    // 破棄済みインスタンスに触れないよう、Cancelとセットで必ずnullへ戻す
    _cancellationTokenSource.Cancel();
    _cancellationTokenSource.Dispose();
    _cancellationTokenSource = null;
  }

  private TextMeshProUGUI GetActiveText() {
    if (_activeVariant == null) return null;
    return _activeVariant.Text;
  }

  private void ApplyVariant() {
    var previousVariant = _activeVariant;
    _activeVariant = null;
    // 現在のタイプに一致するバリアントだけを表示する
    foreach (var windowVariant in _windowVariants) {
      bool isActive = windowVariant.Type == _messageWindowType;
      if (isActive) _activeVariant = windowVariant;
      if (windowVariant.Root != null) windowVariant.Root.SetActive(isActive);
    }
    Assertion.Assert(_activeVariant != null, $"WindowVariant is not found. Type: {_messageWindowType}");

    // 別のバリアントへ移ったら、前のTextで進行中の再生は打ち切る
    if (previousVariant != _activeVariant) StopText(previousVariant?.Text);
  }
}

}