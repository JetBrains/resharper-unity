#define FEATURE_X
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if FEATURE_X
    public void Probe()
    {
        var type = typeof(Feature{caret}Gadget);
    }
#endif
}
