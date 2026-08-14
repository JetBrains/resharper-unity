#define UNITY_EDITOR_OSX
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if UNITY_EDITOR_OSX
    public void Refresh()
    {
        AssetData{caret}base.Refresh();
    }
#endif
}
