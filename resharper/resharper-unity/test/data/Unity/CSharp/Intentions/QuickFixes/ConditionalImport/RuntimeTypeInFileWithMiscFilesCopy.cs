using UnityEngine;

public class TestClass : MonoBehaviour
{
#if EDITOR_ONLY
    public void Dump()
    {
        var builder = new StringBuil{caret}der();
    }
#endif
}
