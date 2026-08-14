#define UNITY_ANDROID
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if UNITY_ANDROID
    public void Refresh()
    {
        AssetData{caret}base.Refresh();
    }
#endif
}
