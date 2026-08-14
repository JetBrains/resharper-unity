using AssetDb = UnityEditor.AssetDatabase;
using static UnityEditor.AssetDatabase;
using ObjectAlias = UnityEngine.Object;
using UnityEngine;

public class TestClass : MonoBehaviour
{
    public ObjectAlias Target;

#if UNITY_EDITOR
    public void DoRefresh()
    {
        AssetDb.Refresh();
        Refresh();
    }
#endif
}
