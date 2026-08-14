using UnityEditor;
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if UNITY_EDITOR
    public void Refresh()
    {
        AssetDatabase.Refresh();
    }
#endif
}
