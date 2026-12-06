using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LimeLibrary.UI.View;
using UnityEngine;

namespace LimeLibrary.UI.MessageWindow {

public class MessageWindowManager : MonoBehaviour {
  [SerializeField]
  private MessageWindow _messageWindow;
  [SerializeField]
  private Camera _camera;

  private int _hideGeneration;

  public async UniTask Initialize() {
    await _messageWindow.Initialize(_camera);
  }

  // MessageMainWindow ========================================================

  public bool IsShowMessageMainWindow() {
    return _messageWindow.MessageMainWindow.State is UIViewState.Show or UIViewState.Showing;
  }

  public async UniTask ShowMessageMainWindow(MessageWindowType messageWindowType, CancellationToken cancellationToken) {
    if (IsShowMessageMainWindow() && _messageWindow.MessageMainWindow.MessageWindowType == messageWindowType) return;

    var showTaskList = new List<UniTask>();
    if (messageWindowType == MessageWindowType.System) {
      showTaskList.Add(HideSpeakerWindow(cancellationToken));
    }
    _messageWindow.MessageMainWindow.MessageWindowType = messageWindowType;
    ApplyMainWindowAnchor();
    showTaskList.Add(_messageWindow.MessageMainWindow.Show(cancellationToken));

    await showTaskList;
  }

  public async UniTask HideMessageMainWindow(CancellationToken cancellationToken) {
    if (!IsShowMessageMainWindow()) return;
    _hideGeneration++;
    await UniTask.WhenAll(
      HideSpeakerWindow(cancellationToken),
      _messageWindow.MessageMainWindow.Hide(cancellationToken));
  }

  public async UniTask ShowMainText(string text, MessageWindowType messageWindowType, CancellationToken cancellationToken, float durationMultiplier = 1.0f) {
    // ウィンドウが出きってから文字を流す
    var showWindowTask = ShowMessageMainWindowBeforeText(messageWindowType, cancellationToken);
    await _messageWindow.MessageMainWindow.ShowText(text, cancellationToken, durationMultiplier, showWindowTask);
  }

  private async UniTask ShowMessageMainWindowBeforeText(MessageWindowType messageWindowType, CancellationToken cancellationToken) {
    int hideGeneration = _hideGeneration;
    // NOTE: 先に始まった表示の途中なら待たない。先の表示が打ち切られると Showing のまま残り、待ちが抜けなくなるため
    await ShowMessageMainWindow(messageWindowType, cancellationToken);
    // 出しきるまでに閉じる要求が来たら、開き直していても文字は流さない
    if (hideGeneration != _hideGeneration || !IsShowMessageMainWindow()) throw new OperationCanceledException(cancellationToken);
  }

  public async UniTask WaitMainText(CancellationToken cancellationToken) {
    if (!IsShowMessageMainWindow()) return;
    await _messageWindow.MessageMainWindow.WaitText(cancellationToken);
  }

  public void SkipMainText() {
    if (!IsShowMessageMainWindow()) return;
    _messageWindow.MessageMainWindow.SkipText();
  }

  // KeyWait ==================================================================

  public bool IsShowKeyWait() {
    return _messageWindow.KeyWait.State is UIViewState.Show or UIViewState.Showing;
  }

  public UniTask ShowKeyWait(CancellationToken cancellationToken) {
    if (IsShowKeyWait()) return UniTask.CompletedTask;
    return _messageWindow.KeyWait.Show(cancellationToken);
  }

  public UniTask HideKeyWait(CancellationToken cancellationToken) {
    if (!IsShowKeyWait()) return UniTask.CompletedTask;
    return _messageWindow.KeyWait.Hide(cancellationToken);
  }

  // ChoiceWindow =============================================================

  public bool IsShowChoiceWindow() {
    return _messageWindow.ChoiceWindow.State is UIViewState.Show or UIViewState.Showing;
  }

  public async UniTask ShowChoiceWindow(CancellationToken cancellationToken, bool isEnableCancel, params string[] choiceTextList) {
    if (IsShowChoiceWindow()) return;
    _messageWindow.ChoiceWindow.IsEnableCancel = isEnableCancel;
    _messageWindow.ChoiceWindow.ClearChoice();
    foreach (string choiceText in choiceTextList) {
      _messageWindow.ChoiceWindow.AddChoice(choiceText);
    }
    await _messageWindow.ChoiceWindow.Show(cancellationToken);
  }

  public async UniTask<int> WaitChoiceWindowSelect(CancellationToken cancellationToken) {
    return await _messageWindow.ChoiceWindow.WaitSelect(cancellationToken);
  }

  public UniTask HideChoiceWindow(CancellationToken cancellationToken) {
    if (!IsShowChoiceWindow()) return UniTask.CompletedTask;
    return _messageWindow.ChoiceWindow.Hide(cancellationToken);
  }

  // SpeakerWindow =============================================================

  public bool IsShowSpeakerWindow() {
    return _messageWindow.SpeakerWindow.State is UIViewState.Show or UIViewState.Showing;
  }

  public async UniTask ShowSpeakerWindow(string speakerText, CancellationToken cancellationToken) {
    if (IsShowSpeakerWindow()) return;
    _messageWindow.SpeakerWindow.SetSpeakerText(speakerText);
    await _messageWindow.SpeakerWindow.Show(cancellationToken);
  }

  public async UniTask HideSpeakerWindow(CancellationToken cancellationToken) {
    if (!IsShowSpeakerWindow()) return;
    await _messageWindow.SpeakerWindow.Hide(cancellationToken);
  }

  // Anchor ===================================================================

  private void ApplyMainWindowAnchor() {
    // アンカーを持つバリアントのときだけ、その配置を各パーツへ写す
    var messageMainWindow = _messageWindow.MessageMainWindow;
    CopyRectTransform(messageMainWindow.SpeakerAnchor, _messageWindow.SpeakerWindow.RectTransform);
    CopyRectTransform(messageMainWindow.KeyWaitAnchor, _messageWindow.KeyWait.RectTransform);
  }

  private static void CopyRectTransform(RectTransform source, RectTransform target) {
    if (source == null) return;
    target.anchorMin = source.anchorMin;
    target.anchorMax = source.anchorMax;
    target.pivot = source.pivot;
    target.anchoredPosition = source.anchoredPosition;
    target.sizeDelta = source.sizeDelta;
  }
}

}