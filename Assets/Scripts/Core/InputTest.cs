using UnityEngine;

public class InputTest : MonoBehaviour
{
    GameControls c;

    void Awake()     { c = new GameControls(); }
    void OnEnable()  { c.Player.Enable(); }
    void OnDisable() { c.Player.Disable(); }

    void Update()
    {
        float x = c.Player.Move.ReadValue<float>();
        if (x != 0f) Debug.Log("Move " + x);
        if (c.Player.Jump.WasPressedThisFrame())   Debug.Log("Jump");
        if (c.Player.Attack.WasPressedThisFrame()) Debug.Log("Attack");
        if (c.Player.Dash.WasPressedThisFrame())   Debug.Log("Dash");
        if (c.Player.Special.WasPressedThisFrame()) Debug.Log("Special");
    }
}
