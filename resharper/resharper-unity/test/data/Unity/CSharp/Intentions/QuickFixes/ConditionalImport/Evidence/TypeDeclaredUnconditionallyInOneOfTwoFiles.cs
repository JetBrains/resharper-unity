#define FOO
using UnityEngine;

namespace FooLib
{
    public static class FooGadget
    {
    }
}

public class TestClass : MonoBehaviour
{
#if FOO
    public void Probe()
    {
        var type = typeof(OtherFoo{caret}Gadget);
    }
#endif
}
