#define UNITY_EDITOR
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if UNITY_EDITOR
    public void Dump()
    {
        var builder = new StringBuil{caret}der();
    }
#endif
}
