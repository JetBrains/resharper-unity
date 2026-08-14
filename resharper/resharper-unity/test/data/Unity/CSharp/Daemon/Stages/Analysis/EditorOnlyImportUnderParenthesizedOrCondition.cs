#define UNITY_EDITOR
#if (UNITY_EDITOR || FOO)
using UnityEditor;
#endif
using UnityEngine;

public class TestClass : MonoBehaviour
{
}
