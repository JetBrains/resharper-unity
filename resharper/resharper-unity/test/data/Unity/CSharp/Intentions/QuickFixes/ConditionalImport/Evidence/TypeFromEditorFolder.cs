#define UNITY_EDITOR
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if UNITY_EDITOR
    public void Probe()
    {
        var type = typeof(Editor{caret}Gadget);
    }
#endif
}
