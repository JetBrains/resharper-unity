#define UNITY_EDITOR
#define FOO
#if UNITY_EDITOR && FOO
using UnityEditor;
#endif
using UnityEngine;

public class TestClass : MonoBehaviour
{
}
