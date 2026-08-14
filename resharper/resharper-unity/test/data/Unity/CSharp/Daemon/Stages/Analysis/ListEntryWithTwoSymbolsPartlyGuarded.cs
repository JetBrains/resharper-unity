#define FEATURE_A
#define FEATURE_B
#if FEATURE_A
using PlainLib;
#endif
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
}
