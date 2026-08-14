using System.Text;
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if UNITY_EDITOR
    public void Dump()
    {
        var builder = new StringBuilder();
    }
#endif
}
