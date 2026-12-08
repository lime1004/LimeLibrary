using System.Threading;
using UnityEngine;
using LimeLibrary.Extensions;
using LimeLibrary.Utility;

#if LIME_R3
using R3;
#endif

#if LIME_UNITASK
using Cysharp.Threading.Tasks;
#endif

#if LIME_ADDRESSABLES
using System.Collections.Generic;
using System.Linq;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
#endif

namespace LimeLibrary.Resource {

/// <summary>
/// リソースロード静的クラス
/// </summary>
public static class ResourceLoader {
#if LIME_ADDRESSABLES
  /// <summary>
  /// リソースの同期ロード
  /// </summary>
  public static DynamicResource<T> Load<T>(string address) where T : class {
    var asyncOperationHandle = Addressables.LoadAssetAsync<T>(address);
    var resource = asyncOperationHandle.WaitForCompletion();
    var status = asyncOperationHandle.Status;
    if (status != AsyncOperationStatus.Succeeded) {
      if (asyncOperationHandle.IsValid()) Addressables.Release(asyncOperationHandle);
      AssertIfFailed(status, address);
      return new DynamicResource<T>(null);
    }
    return ToDynamicResource(resource, asyncOperationHandle);
  }

#if LIME_UNITASK
  /// <summary>
  /// リソースの非同期ロード
  /// </summary>
  public static async UniTask<DynamicResource<T>> LoadAsync<T>(string address, CancellationToken cancellationToken) where T : class {
    var asyncOperationHandle = Addressables.LoadAssetAsync<T>(address);
    T resource;
    try {
      resource = await asyncOperationHandle.WithCancellation(cancellationToken);
    } catch {
      if (asyncOperationHandle.IsValid()) {
        if (asyncOperationHandle.IsDone) {
          Addressables.Release(asyncOperationHandle);
        } else {
          asyncOperationHandle.Completed += h => Addressables.Release(h);
        }
      }
      throw;
    }
    var status = asyncOperationHandle.Status;
    if (status != AsyncOperationStatus.Succeeded) {
      if (asyncOperationHandle.IsValid()) Addressables.Release(asyncOperationHandle);
      AssertIfFailed(status, address);
      return new DynamicResource<T>(null);
    }
    return ToDynamicResource(resource, asyncOperationHandle);
  }
#endif

#if LIME_UNITASK
  /// <summary>
  /// シーンの非同期ロード
  /// </summary>
  public static async UniTask<SceneInstance> LoadSceneAsync(string address, LoadSceneMode loadSceneMode, CancellationToken cancellationToken) {
    var asyncOperationHandle = Addressables.LoadSceneAsync(address, loadSceneMode);
    var resource = await asyncOperationHandle.WithCancellation(cancellationToken);
    if (AssertIfFailed(asyncOperationHandle, address)) return default;
    return resource;
  }

  /// <summary>
  /// シーンのアンロード
  /// </summary>
  public static async UniTask UnloadSceneAsync(SceneInstance sceneInstance, CancellationToken cancellationToken) {
    var asyncOperationHandle = Addressables.UnloadSceneAsync(sceneInstance);
    await asyncOperationHandle.WithCancellation(cancellationToken);
  }
#endif

  /// <summary>
  /// GameObjectを同期ロードしてInstantiate
  /// </summary>
  public static GameObject Instantiate(string address, Transform parent = null) {
    return InstantiatePrefab(Load<GameObject>(address), parent);
  }

  /// <summary>
  /// GameObjectを同期ロードしてInstantiate
  /// 元GameObjectを破棄しない
  /// </summary>
  public static (GameObject, DynamicResource<GameObject>) InstantiateWithResource(string address, Transform parent = null) {
    var prefab = Load<GameObject>(address);
    return (!prefab.HasResource() ? null : UnityUtility.Instantiate(prefab.Resource, parent), prefab);
  }

#if LIME_UNITASK
  /// <summary>
  /// GameObjectを非同期ロードしてInstantiate
  /// </summary>
  public static async UniTask<GameObject> InstantiateAsync(string address, CancellationToken cancellationToken, Transform parent = null) {
    return InstantiatePrefab(await LoadAsync<GameObject>(address, cancellationToken), parent, cancellationToken);
  }

  /// <summary>
  /// GameObjectを非同期ロードしてInstantiate
  /// 元GameObjectを破棄しない
  /// </summary>
  public static async UniTask<(GameObject, DynamicResource<GameObject>)> InstantiateWithResourceAsync(
    string address,
    CancellationToken cancellationToken,
    Transform parent = null,
    Vector3? position = null,
    Quaternion? rotation = null) {
    var prefab = await LoadAsync<GameObject>(address, cancellationToken);

    var pos = position ?? Vector3.zero;
    var rot = rotation ?? Quaternion.identity;
    return (!prefab.HasResource() ? null : UnityUtility.Instantiate(prefab.Resource, pos, rot, parent), prefab);
  }
#endif

  /// <summary>
  /// リソースのラベルによる同期ロード
  /// </summary>
  public static DynamicResource<IList<T>> LoadWithLabel<T>(string label) where T : Object {
    var asyncOperationHandle = Addressables.LoadAssetsAsync<T>((object) label, null);
    var resourceList = asyncOperationHandle.WaitForCompletion();
    var status = asyncOperationHandle.Status;
    if (status != AsyncOperationStatus.Succeeded) {
      if (asyncOperationHandle.IsValid()) Addressables.Release(asyncOperationHandle);
      AssertIfFailed(status, label);
      return new DynamicResource<IList<T>>(null);
    }
    return ToDynamicResource(resourceList, asyncOperationHandle);
  }

#if LIME_UNITASK
  /// <summary>
  /// リソースのラベルによる非同期ロード
  /// </summary>
  public static async UniTask<DynamicResource<IList<T>>> LoadAsyncWithLabel<T>(string label, CancellationToken cancellationToken) where T : Object {
    var asyncOperationHandle = Addressables.LoadAssetsAsync<T>((object) label, null);
    IList<T> resourceList;
    try {
      resourceList = await asyncOperationHandle.WithCancellation(cancellationToken);
    } catch {
      if (asyncOperationHandle.IsValid()) {
        if (asyncOperationHandle.IsDone) {
          Addressables.Release(asyncOperationHandle);
        } else {
          asyncOperationHandle.Completed += h => Addressables.Release(h);
        }
      }
      throw;
    }
    var status = asyncOperationHandle.Status;
    if (status != AsyncOperationStatus.Succeeded) {
      if (asyncOperationHandle.IsValid()) Addressables.Release(asyncOperationHandle);
      AssertIfFailed(status, label);
      return new DynamicResource<IList<T>>(null);
    }
    return ToDynamicResource(resourceList, asyncOperationHandle);
  }
#endif

  private static DynamicResource<T> ToDynamicResource<T>(T resource, AsyncOperationHandle<T> handle) where T : class {
    var dynamicResource = new DynamicResource<T>(resource, handle);
#if LIME_R3
    dynamicResource.AddTo(R3Extensions.Lifespan.Application);
#endif
    return dynamicResource;
  }

  private static bool AssertIfFailed(AsyncOperationHandle asyncOperationHandle, string str) {
    return AssertIfFailed(asyncOperationHandle.Status, str);
  }

  private static bool AssertIfFailed(AsyncOperationStatus status, string str) {
    if (status != AsyncOperationStatus.Succeeded) {
      Assertion.Assert(false, "リソースが見つかりません. " + str);
      return true;
    }
    return false;
  }

  /// <summary>
  /// リソースの存在チェック
  /// </summary>
  public static bool Exists(string address) {
    var asyncOperationHandle = Addressables.LoadResourceLocationsAsync(address);
    var list = asyncOperationHandle.WaitForCompletion();
    return list.Any();
  }

  public static bool Exists<T>(string address) {
    var asyncOperationHandle = Addressables.LoadResourceLocationsAsync(address, typeof(T));
    var locations = asyncOperationHandle.WaitForCompletion();
    return locations.Any();
  }

#else
  // Resourcesフォルダ利用想定

  /// <summary>
  /// リソースの同期ロード
  /// </summary>
  public static DynamicResource<T> Load<T>(string path) where T : class {
    var resource = Resources.Load<Object>(path);
    return ToDynamicResource(resource as T);
  }

#if LIME_UNITASK
  /// <summary>
  /// リソースの非同期ロード
  /// </summary>
  public static async UniTask<DynamicResource<T>> LoadAsync<T>(string path, CancellationToken cancellationToken) where T : class {
    var resource = await Resources.LoadAsync<Object>(path).WithCancellation(cancellationToken);
    return ToDynamicResource(resource as T);
  }
#endif

  /// <summary>
  /// GameObjectを同期ロードしてInstantiate
  /// </summary>
  public static GameObject Instantiate(string path, Transform parent = null) {
    return InstantiatePrefab(Load<GameObject>(path), parent);
  }

  /// <summary>
  /// GameObjectを同期ロードしてInstantiate
  /// 元GameObjectを破棄しない
  /// </summary>
  public static (GameObject, DynamicResource<GameObject>) InstantiateWithResource(string path, Transform parent = null) {
    var prefab = Load<GameObject>(path);
    return (!prefab.HasResource() ? null : UnityUtility.Instantiate(prefab.Resource, parent), prefab);
  }

#if LIME_UNITASK
  /// <summary>
  /// GameObjectを非同期ロードしてInstantiate
  /// </summary>
  public static async UniTask<GameObject> InstantiateAsync(string path, CancellationToken cancellationToken, Transform parent = null) {
    return InstantiatePrefab(await LoadAsync<GameObject>(path, cancellationToken), parent, cancellationToken);
  }

  /// <summary>
  /// GameObjectを非同期ロードしてInstantiate
  /// 元GameObjectを破棄しない
  /// </summary>
  public static async UniTask<(GameObject, DynamicResource<GameObject>)> InstantiateWithResourceAsync(
    string path,
    CancellationToken cancellationToken,
    Transform parent = null,
    Vector3? position = null,
    Quaternion? rotation = null) {
    var prefab = await LoadAsync<GameObject>(path, cancellationToken);
    var pos = position ?? Vector3.zero;
    var rot = rotation ?? Quaternion.identity;
    return (!prefab.HasResource() ? null : UnityUtility.Instantiate(prefab.Resource, pos, rot, parent), prefab);
  }
#endif

  private static DynamicResource<T> ToDynamicResource<T>(T resource) where T : class {
    var dynamicResource = new DynamicResource<T>(resource);
#if LIME_R3
    dynamicResource.AddTo(R3Extensions.Lifespan.Application);
#endif
    return dynamicResource;
  }

  /// <summary>
  /// リソースの存在チェック
  /// </summary>
  public static bool Exists(string path) {
    var resource = Resources.Load(path);
    bool exists = resource != null;
    Resources.UnloadAsset(resource);
    return exists;
  }
#endif

  private static GameObject InstantiatePrefab(DynamicResource<GameObject> prefab, Transform parent, CancellationToken cancellationToken = default) {
    GameObject instance = null;
    try {
      cancellationToken.ThrowIfCancellationRequested();
      if (!prefab.HasResource()) return null;
      instance = UnityUtility.Instantiate(prefab.Resource, parent);
      if (instance == null) return null;

#if LIME_R3
      prefab.AddTo(instance);
#else
      instance.AddComponent<PrefabResourceLifetime>().Bind(prefab);
#endif
      prefab = null;
      return instance;
    } finally {
      if (prefab != null) {
        if (instance != null) Object.Destroy(instance);
        prefab.Dispose();
      }
    }
  }
}

}