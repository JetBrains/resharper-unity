#define FOO
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if FOO
    public void Use()
    {
        var value = new TypeFrom{caret}Foo();
    }
#endif
}

namespace ZConsoleApplication1
{
    public class TypeFromFoo
    {
    }
}
