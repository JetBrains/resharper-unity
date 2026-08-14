using UnityEditor;
using UnityEngine;

public class TestClass : MonoBehaviour
{
    public void Save()
    {
        AssetDatabase.Refresh();
    }

#if UNITY_EDITOR
    public void Refresh()
    {
        AssetDatabase.Refresh();
    }
#endif
}
