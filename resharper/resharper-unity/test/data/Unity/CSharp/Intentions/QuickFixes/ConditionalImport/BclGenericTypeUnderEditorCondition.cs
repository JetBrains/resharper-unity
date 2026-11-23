#define UNITY_EDITOR
using System.Reflection;
using UnityEngine;

public class TestClass : MonoBehaviour
{
    private void Start()
    {
#if UNITY_EDITOR
        Li{caret}st t2 = new List<string>();
#endif
    }
}
