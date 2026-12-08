#if !LIME_R3
using System.Threading.Tasks;
using UnityEngine;

namespace LimeLibrary.Resource {

internal sealed class PrefabResourceLifetime : MonoBehaviour {
  private DynamicResource<GameObject> _prefab;
  private bool _awakened;

  internal void Bind(DynamicResource<GameObject> prefab) {
    _prefab = prefab;
    if (!_awakened) WatchUntilAwake();
  }

  private void Awake() {
    _awakened = true;
  }

  private void OnDestroy() {
    _prefab?.Dispose();
  }

  private async void WatchUntilAwake() {
    // NOTE: 一度もアクティブにならずに破棄されると OnDestroy が呼ばれないため、Awake まで監視する
    while (!_awakened && this != null) {
      await Task.Yield();
    }
    if (!_awakened) _prefab.Dispose();
  }
}

}
#endif