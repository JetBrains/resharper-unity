#define UNITY_EDITOR_TOOLS
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if UNITY_EDITOR_TOOLS
    public void Refresh()
    {
        AssetData{caret}base.Refresh();
    }
#endif
}
