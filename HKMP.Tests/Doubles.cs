using System.Collections;
using System.Collections.Generic;
namespace UnityEngine {
    public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } }
    public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; } }
 public class GameObject {
  public string name; public bool activeSelf=true, activeInHierarchy=true, Managed;
  public Transform transform; public SceneManagement.Scene scene;
  public GameObject(string name, SceneManagement.Scene scene) { this.name=name; this.scene=scene; transform=new Transform { gameObject=this }; }
  public void SetActive(bool value) { activeSelf=value; activeInHierarchy=value; }
  public GameObject Child(string name, bool active=true) { var child=new GameObject(name,scene); child.SetActive(active); transform.Children.Add(child.transform); child.transform.parent=transform; return child; }
 }
 public class Transform : IEnumerable {
  public GameObject gameObject; public Transform parent; public string name => gameObject.name; public readonly List<Transform> Children=new List<Transform>();
  public IEnumerator GetEnumerator()=>Children.GetEnumerator();
 }
}
namespace UnityEngine.SceneManagement { public class Scene { public Scene(string name) {} } }
namespace Hkmp.Game.Client.Entity {
 internal static class EntityRegistry { public static int Lookups; public static bool TryGetEntry(UnityEngine.GameObject obj,out object entry) { Lookups++; entry=null; return obj.Managed; } }
}
// The settings hold the keybinds and the server's rules, which need the game or HKMP's menu to exist.
namespace Hkmp.Menu { public class Keybinds { } }
namespace Hkmp.Game.Settings { public class ServerSettings { } }
namespace Modding.Converters {
 public class PlayerActionSetConverter : Newtonsoft.Json.JsonConverter {
  public override bool CanConvert(System.Type type) => type == typeof(Hkmp.Menu.Keybinds);
  public override object ReadJson(Newtonsoft.Json.JsonReader reader, System.Type type, object existing, Newtonsoft.Json.JsonSerializer serializer) { reader.Skip(); return existing; }
  public override void WriteJson(Newtonsoft.Json.JsonWriter writer, object value, Newtonsoft.Json.JsonSerializer serializer) => writer.WriteNull();
 }
}
