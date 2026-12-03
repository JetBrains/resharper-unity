#define FEATURE_Y
using UnityEngine;

#if FEATURE_X
#elif FEATURE_Y
namespace ElifLib
{
    public static class ElifGadget
    {
        public static void Run() { }
    }
}
#endif

public class TestClass : MonoBehaviour
{
#if FEATURE_Y
    public void Probe()
    {
        Elif{caret}Gadget.Run();
    }
#endif
}
