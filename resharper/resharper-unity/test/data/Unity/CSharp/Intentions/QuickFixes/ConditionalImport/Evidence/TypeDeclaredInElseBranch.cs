#define FEATURE_X
using UnityEngine;

public class TestClass : MonoBehaviour
{
#if FEATURE_X
    public void Probe()
    {
        Else{caret}Gadget.Run();
    }
#endif
}
