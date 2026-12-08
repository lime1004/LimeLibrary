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
    var source = prefab.GetComponentInChildren<MessageMainWindow>(true);
    foreach (var text in source.GetComponentsInChildren<TextMeshProUGUI>(true)) {
      Assume.That(text.font != null, Is.True, "本文のテストには TMP のフォントアセットが必要");
    }
    using var serializedWindow = new SerializedObject(source);
    var settings = serializedWindow.FindProperty("_messageWindowSettings").objectReferenceValue as MessageWindowSettings;
    Assume.That(settings != null, Is.True, "文字送りの設定アセットが必要");
    Assume.That(settings.ShowTextDurationEveryChar, Is.GreaterThan(0f), "文字送りのテストには正の表示時間が必要");

    _window = Object.Instantiate(source);
    _window.MessageWindowType = MessageWindowType.Talk;
  }

  [TearDown]
  public void TearDown() {
    if (_window != null) Object.DestroyImmediate(_window.gameObject);
  }

  [UnityTest]
  public IEnumerator 文字送りの各段階で先頭文字の基準線と頂点の高さが変わらない() => UniTask.ToCoroutine(async () => {
    const string prefix = "AB";
    const string message = prefix + "<size=200%>C</size>";
    const float tolerance = 0.001f;
    var text = _window.GetComponentInChildren<TextMeshProUGUI>();
    text.maxVisibleCharacters = int.MaxValue;
    text.text = message;
    text.ForceMeshUpdate();
    var first = text.textInfo.characterInfo[0];
    float baseline = first.baseLine;
    float vertexY = text.textInfo.meshInfo[first.materialReferenceIndex].vertices[first.vertexIndex].y;

    text.text = prefix;
    text.ForceMeshUpdate();
    Assert.That(text.textInfo.characterInfo[0].baseLine, Is.GreaterThan(baseline + tolerance));

    var wait = new UniTaskCompletionSource();
    using var cancellation = new CancellationTokenSource();
    try {
      var show = _window.ShowText(message, cancellation.Token, waitBeforePlay: wait.Task);
      Assert.That(text.text, Is.Empty);
      wait.TrySetResult();
      Assert.That(text.text, Is.EqualTo(message));
      Assert.That(text.maxVisibleCharacters, Is.Zero);
      int characterCount = text.textInfo.characterCount;
      Assert.That(characterCount, Is.EqualTo(3));
      for (int visible = 1; visible <= characterCount; visible++) {
        text.maxVisibleCharacters = visible;
        text.ForceMeshUpdate();
        first = text.textInfo.characterInfo[0];
        Assert.That(first.isVisible, Is.True);
        Assert.That(first.baseLine, Is.EqualTo(baseline).Within(tolerance), $"表示文字数 {visible}");
        float actualY = text.textInfo.meshInfo[first.materialReferenceIndex].vertices[first.vertexIndex].y;
        Assert.That(actualY, Is.EqualTo(vertexY).Within(tolerance), $"表示文字数 {visible}");
      }

      // NOTE: 末尾まで表示したループの後で、スキップが残りの字を表示することを確かめる
      text.maxVisibleCharacters = 1;
      _window.SkipText();
      Assert.That(text.maxVisibleCharacters, Is.GreaterThanOrEqualTo(characterCount));
      text.ForceMeshUpdate();
      Assert.That(text.textInfo.characterInfo[characterCount - 1].isVisible, Is.True);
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

  [UnityTest]
  public IEnumerator 途中で本文が差し替わった場合はキャンセルしても新しい本文が残る() => UniTask.ToCoroutine(async () => {
    var text = _window.GetComponentInChildren<TextMeshProUGUI>();
    using var cancellation = new CancellationTokenSource();
    var show = _window.ShowText("ABCD", cancellation.Token);
    text.maxVisibleCharacters = 1;
    text.text = "replacement";
    cancellation.Cancel();
    Assert.That(await show, Is.True);
    Assert.That(text.text, Is.EqualTo("replacement"));
    Assert.That(text.maxVisibleCharacters, Is.EqualTo(int.MaxValue));
  });

  [Test]
  public void Canvasがないときは前の本文の文字数が残っていても全文を即時表示する() {
    const string message = "<color=red>ABCDE</color>";
    var text = _window.GetComponentInChildren<TextMeshProUGUI>();
    text.maxVisibleCharacters = int.MaxValue;
    text.text = "AB";
    text.ForceMeshUpdate();
    var parent = text.transform.parent;
    try {
      text.transform.SetParent(null, false);
      Assert.That(text.canvas == null, Is.True);
      Assert.That(text.textInfo.characterCount, Is.EqualTo(2));
      text.maxVisibleCharacters = 1;
      var show = _window.ShowText(message, CancellationToken.None);
      Assert.That(show.Status, Is.EqualTo(UniTaskStatus.Succeeded));
      Assert.That(show.GetAwaiter().GetResult(), Is.False);
      Assert.That(text.text, Is.EqualTo(message));
      Assert.That(text.maxVisibleCharacters, Is.EqualTo(int.MaxValue));
    } finally {
      text.transform.SetParent(parent, false);
    }
  }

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
