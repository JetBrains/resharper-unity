#define UNITY_EDITOR
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if UNITY_EDITOR
    public void Refresh()
    {
        AssetData{caret}base.Refresh();
    }
#endif

    public void Report()
    {
        var builder = new StringBuilder();
    }
}
