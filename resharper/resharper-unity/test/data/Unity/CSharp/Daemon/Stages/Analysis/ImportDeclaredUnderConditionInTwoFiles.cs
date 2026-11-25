#define FOO
using FooLib;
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
}
