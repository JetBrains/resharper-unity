#define UNITY_EDITOR
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if UNITY_EDITOR || FOO
    public void Refresh()
    {
        AssetData{caret}base.Refresh();
    }
#endif
}
