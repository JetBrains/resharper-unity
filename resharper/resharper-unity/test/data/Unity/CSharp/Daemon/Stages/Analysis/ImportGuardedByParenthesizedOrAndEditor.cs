#define UNITY_EDITOR
#define FOO
#if (FOO || BAR) && UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

public class TestClass : MonoBehaviour
{
}
