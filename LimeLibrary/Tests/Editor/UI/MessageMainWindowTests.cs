using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using LimeLibrary.UI.MessageWindow;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace LimeLibrary.Tests.UI {

public class MessageMainWindowTests {
  private MessageMainWindow _window;

  [SetUp]
  public void SetUp() {
    string path = AssetDatabase.GUIDToAssetPath("3b10623f996ef65488b7c1099cb86ae3");
    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
    _window = Object.Instantiate(prefab.GetComponentInChildren<MessageMainWindow>(true));
    _window.MessageWindowType = MessageWindowType.Talk;
  }

  [TearDown]
  public void TearDown() {
    Object.DestroyImmediate(_window.gameObject);
  }

  [UnityTest]
  public IEnumerator 表示待ちの後に全文の行を組みスキップで全文を表示する() => UniTask.ToCoroutine(async () => {
    const string message = "A<size=200%>B</size>";
    var text = _window.GetComponentInChildren<TextMeshProUGUI>();
    var wait = new UniTaskCompletionSource();
    using var cancellation = new CancellationTokenSource();
    try {
      var show = _window.ShowText(message, cancellation.Token, waitBeforePlay: wait.Task);
      Assert.That(text.text, Is.Empty);
      wait.TrySetResult();
      Assert.That(text.text, Is.EqualTo(message));
      Assert.That(text.maxVisibleCharacters, Is.Zero);
      Assert.That(text.textInfo.characterCount, Is.EqualTo(2));
      float baseline = text.textInfo.characterInfo[0].baseLine;

      _window.SkipText();
      Assert.That(text.maxVisibleCharacters, Is.GreaterThanOrEqualTo(2));
      text.ForceMeshUpdate();
      Assert.That(text.textInfo.characterInfo[0].baseLine, Is.EqualTo(baseline).Within(0.001f));
      Assert.That(text.textInfo.characterInfo[1].isVisible, Is.True);
      Assert.That(await show, Is.True);

      text.text = "ABCDE";
      text.ForceMeshUpdate();
      Assert.That(text.textInfo.characterInfo[4].isVisible, Is.True);
    } finally {
      cancellation.Cancel();
      wait.TrySetResult();
    }
  });

  [UnityTest]
  public IEnumerator 途中でキャンセルすると表示済みの字だけが残り次の本文には制限がかからない() => UniTask.ToCoroutine(async () => {
    var text = _window.GetComponentInChildren<TextMeshProUGUI>();
    using var cancellation = new CancellationTokenSource();
    var show = _window.ShowText("<b>A</b>BCD", cancellation.Token);
    // NOTE: フレーム時間に依存せず、1文字まで表示した状態で中断する
    text.maxVisibleCharacters = 1;
    cancellation.Cancel();
    Assert.That(await show, Is.True);

    text.ForceMeshUpdate();
    Assert.That(text.textInfo.characterCount, Is.EqualTo(1));
    Assert.That(text.textInfo.characterInfo[0].character, Is.EqualTo('A'));
    text.text = "EFGH";
    text.ForceMeshUpdate();
    Assert.That(text.textInfo.characterInfo[3].isVisible, Is.True);
  });

  [Test]
  public void バリアントを往復しても古い表示待ちが新しい本文やスキップを上書きしない() {
    var talk = _window.GetComponentInChildren<TextMeshProUGUI>();
    var oldWait = new UniTaskCompletionSource();
    var old = _window.ShowText("old", CancellationToken.None, waitBeforePlay: oldWait.Task);
    _window.MessageWindowType = MessageWindowType.System;
    var system = _window.GetComponentInChildren<TextMeshProUGUI>();
    var instant = _window.ShowText("system", CancellationToken.None, 0);
    Assert.That(instant.GetAwaiter().GetResult(), Is.False);
    Assert.That(system.text, Is.EqualTo("system"));

    _window.MessageWindowType = MessageWindowType.Talk;
    var newWait = new UniTaskCompletionSource();
    var current = _window.ShowText("new", CancellationToken.None, waitBeforePlay: newWait.Task);
    oldWait.TrySetResult();
    Assert.That(old.GetAwaiter().GetResult(), Is.True);
    Assert.That(talk.text, Is.Empty);
    _window.SkipText();
    Assert.That(talk.text, Is.EqualTo("new"));
    Assert.That(talk.maxVisibleCharacters, Is.GreaterThanOrEqualTo(3));
    newWait.TrySetResult();
    Assert.That(current.GetAwaiter().GetResult(), Is.True);
  }
}

}
