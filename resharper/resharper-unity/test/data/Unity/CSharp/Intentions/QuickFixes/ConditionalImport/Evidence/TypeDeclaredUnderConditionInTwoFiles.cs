#define FOO
using UnityEngine;

#if FOO
namespace FooLib
{
    public static class FooGadget
    {
    }
}
#endif

public class TestClass : MonoBehaviour
{
#if FOO
    public void Probe()
    {
        var type = typeof(OtherFoo{caret}Gadget);
    }
#endif
}
