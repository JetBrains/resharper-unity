#define FOO
using UnityEngine;

#if FOO
namespace DebugTools
{
    public static class DebugProbe
    {
        public static void Report() { }
    }
}
#endif

public class TestClass : MonoBehaviour
{
#if FOO
    public void Probe()
    {
        DebugPro{caret}be.Report();
    }
#endif
}
