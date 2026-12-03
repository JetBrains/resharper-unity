#define UNITY_EDITOR
using UnityEngine;

namespace EditorTools
{
    public static class RuntimeGadget
    {
    }
}

public class TestClass : MonoBehaviour
{
#if UNITY_EDITOR
    public void Probe()
    {
        var type = typeof(Editor{caret}Gadget);
    }
#endif
}
