#define UNITY_EDITOR
#if FOO
#elif UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

public class TestClass : MonoBehaviour
{
}
