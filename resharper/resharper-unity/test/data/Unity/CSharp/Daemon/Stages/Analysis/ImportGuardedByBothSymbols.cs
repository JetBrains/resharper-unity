#define FEATURE_A
#define FEATURE_B
#if FEATURE_A && FEATURE_B
using NestedLib;
#endif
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
}
