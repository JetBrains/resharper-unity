#if UNITY_EDITOR_OSX
using UnityEditor;
#endif
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if UNITY_EDITOR_OSX
    public void Refresh()
    {
        AssetDatabase.Refresh();
    }
#endif
}
