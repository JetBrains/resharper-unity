#define FEATURE_A
#define FEATURE_B
using UnityEngine;

#if FEATURE_A
#if FEATURE_B
namespace NestedLib
{
    public static class NestedGadget
    {
        public static void Run() { }
    }
}
#endif
#endif

public class TestClass : MonoBehaviour
{
#if FEATURE_A
#if FEATURE_B
    public void Probe()
    {
        Nested{caret}Gadget.Run();
    }
#endif
#endif
}
