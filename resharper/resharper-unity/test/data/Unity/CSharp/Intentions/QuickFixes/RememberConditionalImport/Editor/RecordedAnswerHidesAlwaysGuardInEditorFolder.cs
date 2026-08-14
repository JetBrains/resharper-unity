#define FEATURE_A
using Plain{caret}Lib;
using UnityEngine;

#if FEATURE_A
namespace PlainLib
{
    public static class PlainGadget
    {
        public static void Run() { }
    }
}
#endif

public class TestClass : MonoBehaviour
{
}
