#define FEATURE_A
#define FEATURE_B
using UnityEngine;

namespace PlainLib
{
    public static class PlainGadget
    {
        public static void Run() { }
    }
}

public class TestClass : MonoBehaviour
{
#if FEATURE_A && FEATURE_B
    public void Probe()
    {
        Plain{caret}Gadget.Run();
    }
#endif
}
