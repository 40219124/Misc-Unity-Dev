using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class BufferedBool
{
    private bool _state = false;
    public float BufferLength = 0.1f;
    private float _startTrue;
    private float _endTrue;


    public BufferedBool(bool defaultState, float bufferLength)
    {
        _state = defaultState;
        BufferLength = bufferLength;
    }


    public bool State
    {
        get
        {
            return (Time.time - _endTrue < BufferLength) || _state;
        }
        set
        {
            if (_state != value)
            {
                TimeInState(_state, out float t);
                if (t < BufferLength)
                {
                    _state = value;
                }
            }
            if (value == true)
            {
                if (_state == false)
                {
                    _startTrue = Time.time;
                }
            }
            else
            {
                if (_state == true)
                {
                    _endTrue = Time.time;
                }
            }
            _state = value;

        }
    }

    public bool StateRaw
    {
        get { return _state; }
    }

    public bool TimeInState(bool state, out float time)
    {
        if (state)
        {
            return TimeSpentTrue(out time);
        }
        else
        {
            return TimeSpentFalse(out time);
        }
    }

    // Outputs time since the bool was last made true. Returns true if currently true. Does not use buffer time.
    public bool TimeSpentTrue(out float time)
    {
        if (_state == true)
        {
            time = Time.time - _startTrue;
        }
        else
        {
            time = _endTrue - _startTrue;
        }
        return _state;
    }

    // Outputs time since the bool was last made false. Returns true if currently false. Does not use buffer time.
    public bool TimeSpentFalse(out float time)
    {
        if (_state == false)
        {
            time = Time.time - _endTrue;
        }
        else
        {
            time = _startTrue - _endTrue;
        }
        return !_state;
    }
}

public enum eJumpState
{
    none = -1,
    up,
    down,
    complete
}

public class FirstPersonController : MonoBehaviour
{
    ForestControls InputAsset;

    [SerializeField]
    float Acceleration = 40f;
    [SerializeField]
    float Speed = 5f;
    [SerializeField]
    float SprintMult = 2f;
    [SerializeField]
    float JumpSpeed = 10f;
    [SerializeField]
    float WalkGravBonus = 10f;

    Rigidbody Body;
    Camera Eyes;

    bool _grounded = false;
    float TimeSinceGrounded = 0.0f;
    float CoyoteTime = 0.1f;
    float TimeSinceJump = 0.0f;
    float JumpCD = 0.3f;
    Vector3 LastVel;
    eJumpState JumpState = eJumpState.none;

    BufferedBool GroundedTrig = new BufferedBool(false, 0.1f);
    BufferedBool GroundedPhys = new BufferedBool(false, 0.1f);

    bool Grounded
    {
        get
        {
            return (TimeSinceGrounded < CoyoteTime) || _grounded;
        }
        set
        {
            _grounded = value;
            if (!_grounded)
            {
                TimeSinceGrounded = 0.0f;
            }
            else
            {
                Vector3 newVel = LastVel;
                newVel.y = Body.linearVelocity.y;
                Body.linearVelocity = newVel;
            }
        }
    }

    List<int> GroundingIDsTrig = new List<int>();
    List<int> GroundingIDsPhys = new List<int>();

    // Start is called before the first frame update
    void Start()
    {
        InputAsset = InputHouse.Instance.InputAsset;
        InputAsset.PlayerActive.Jump.started += DoJump;

        Body = GetComponent<Rigidbody>();
        LastVel = Body.linearVelocity;

        Eyes = GetComponentInChildren<Camera>();
    }

    // Update is called once per frame
    void Update()
    {
        DoMovement(InputAsset.PlayerActive.Move.ReadValue<Vector2>());
        DoCamera(InputAsset.PlayerActive.Look.ReadValue<Vector2>());
    }

    private void FixedUpdate()
    {
        DoFall();

        LastVel = Body.linearVelocity;

        TimeSinceGrounded += Time.deltaTime;
        TimeSinceJump += Time.deltaTime;
    }

    void DoJump(InputAction.CallbackContext context)
    {
        if (GroundedTrig.State == false || (TimeSinceJump < JumpCD) || JumpState == eJumpState.up || JumpState == eJumpState.down)
        {
            Debug.Log($"Last Grounded: {TimeSinceGrounded}, Last Jump: {TimeSinceJump}");
            return;
        }
        if (GroundedTrig.TimeSpentFalse(out float timeSinceGrounded))
        {
            if (timeSinceGrounded < CoyoteTime)
            {
                Debug.Log("Coyote jump!");
            }
        }
        Body.linearVelocity -= Vector3.up * Body.linearVelocity.y;
        Body.linearVelocity += Vector3.up * JumpSpeed;
        TimeSinceJump = 0f;
        //GroundedTrig.State = false;
        JumpState = eJumpState.up;
        Debug.Log($"Yump");
    }

    void DoMovement(Vector2 wantedDir)
    {
        if (wantedDir.sqrMagnitude > 1)
        {
            wantedDir = wantedDir.normalized;
        }

        wantedDir = Quaternion.Euler(new Vector3(0f, 0f, -transform.eulerAngles.y)) * wantedDir;

        Vector3 currentVel3D = Body.linearVelocity;
        Vector2 currVel = new Vector2(currentVel3D.x, currentVel3D.z);

        Vector2 desVel = wantedDir * Speed * (InputAsset.PlayerActive.Sprint.IsPressed() && GroundedTrig.State ? SprintMult : 1.0f);

        Vector2 diffVel = desVel - currVel;
        Vector2 changeVel = diffVel.normalized * Acceleration * (GroundedTrig.State ? 1.0f : 0.1f) * Time.deltaTime;
        if (changeVel.sqrMagnitude > diffVel.sqrMagnitude)
        {
            changeVel = diffVel;
        }

        Vector3 newVel3d = currentVel3D + new Vector3(changeVel.x, 0f, changeVel.y);
        Body.linearVelocity = newVel3d;
    }

    void DoCamera(Vector2 lookChangeVector)
    {
        transform.Rotate(Vector3.up, lookChangeVector.x * 120f * Time.deltaTime);

        Vector3 currentRot = Eyes.transform.localEulerAngles;
        currentRot.x += lookChangeVector.y * 90f * Time.deltaTime;
        float clampX = currentRot.x;
        if (clampX > 180)
        {
            clampX -= 360f;
        }
        clampX = Mathf.Clamp(clampX, -90f, 90f);
        currentRot.x = clampX;
        Eyes.transform.localEulerAngles = currentRot;
    }

    void DoFall()
    {
        if (JumpState == eJumpState.up)
        {
            Debug.Log($"UP - {Body.linearVelocity.y}");
            if (Body.linearVelocity.y < 0)
            {
                JumpState = eJumpState.down;
            }
        }
        else if (JumpState == eJumpState.down)
        {
            Debug.Log($"DOWN - {GroundedTrig.State}, {GroundedPhys.State}");
            if (GroundedTrig.State && GroundedPhys.State)
            {
                JumpState = eJumpState.complete;
            }
        }


        if (GroundedPhys.StateRaw == false)
        {
            float bonusGravity = 0.0f; // 0.0f = normal gravity, 1.0f = double
            if (JumpState == eJumpState.down)
            {
                bonusGravity = 1.0f;
            }
            //if (GroundedPhys.TimeSpentFalse(out float timeSinceGrounded))
            //{
            //    if (Mathf.Abs(timeSinceGrounded - TimeSinceJump) > 0.1f)
            if ((JumpState == eJumpState.none || JumpState == eJumpState.complete))
            {
                //Physics.gravity

                bonusGravity = WalkGravBonus;
                // // If going up and not jumping apply extra gravity
                //if (Body.linearVelocity.y > LastVel.y)
                //{
                //    bonusGravity *= -1f;
                //}
            }

            //}
            Body.linearVelocity += bonusGravity * Physics.gravity.y * Time.fixedDeltaTime * Vector3.up;
        }
    }

    private void OnTriggerStay(Collider other)
    {
        // ~~~ TODO: ignore certain colliders as possible "grounds" instead of checking for the set you can jump off
        //if (collision.collider.CompareTag("Ground"))
        //{
        //}


        int colliderID = other.gameObject.GetInstanceID();
        // If not in list, add collider if grounding
        if (!GroundingIDsTrig.Contains(colliderID))
        {
            GroundingIDsTrig.Add(colliderID);
        }

        //if (Grounded != GroundingIDs.Count > 0)
        //{
        //    Grounded = GroundingIDs.Count > 0;
        //}

        if (GroundedTrig.State != GroundingIDsTrig.Count > 0)
        {
            GroundedTrig.State = GroundingIDsTrig.Count > 0;
        }
    }



    private void OnCollisionStay(Collision collision)
    {
        // ~~~ TODO: ignore certain colliders as possible "grounds" instead of checking for the set you can jump off
        //if (collision.collider.CompareTag("Ground"))
        //{
        //}

        //Debug.Log($"{TimeSinceJump},{JumpCD},{Grounded}");
        //Debug.Log($"{TimeSinceJump >= JumpCD},{Grounded}");
        bool testGround = false;
        foreach (var x in collision.contacts)
        {
            testGround |= x.normal.y > 0.7f;
        }

        if (testGround)
        {
            // Debug.Log(100f * Body.linearVelocity.XZ().sqrMagnitude / LastVel.XZ().sqrMagnitude);
        }

        int colliderID = collision.gameObject.GetInstanceID();
        // If not in list, add collider if grounding
        if (!GroundingIDsPhys.Contains(colliderID))
        {
            if (testGround)
            {
                GroundingIDsPhys.Add(colliderID);
            }
        }
        // Else if already in list, remove collider if not grounding
        else
        {
            if (!testGround)
            {
                GroundingIDsPhys.Remove(colliderID);
            }
        }

        if (GroundedPhys.State != GroundingIDsPhys.Count > 0)
        {
            GroundedPhys.State = GroundingIDsPhys.Count > 0;
            // Debug.Log($"{Grounded}, {TimeSinceJump}");
        }
    }

    //private void OnCollisionStay(Collision collision)
    //{
    //    // ~~~ TODO: ignore certain colliders as possible "grounds" instead of checking for the set you can jump off
    //    //if (collision.collider.CompareTag("Ground"))
    //    //{
    //    //}

    //    //Debug.Log($"{TimeSinceJump},{JumpCD},{Grounded}");
    //    //Debug.Log($"{TimeSinceJump >= JumpCD},{Grounded}");
    //    bool testGround = false;
    //    foreach (var x in collision.contacts)
    //    {
    //        testGround |= x.normal.y > 0.7f;
    //    }
    //    int colliderID = collision.gameObject.GetInstanceID();
    //    // If not in list, add collider if grounding
    //    if (!GroundingIDs.Contains(colliderID))
    //    {
    //        if (testGround)
    //        {
    //            GroundingIDs.Add(colliderID);
    //        }
    //    }
    //    // Else if already in list, remove collider if not grounding
    //    else
    //    {
    //        if (!testGround)
    //        {
    //            GroundingIDs.Remove(colliderID);
    //        }
    //    }

    //    if (Grounded != GroundingIDs.Count > 0)
    //    {
    //        Grounded = GroundingIDs.Count > 0;
    //        // Debug.Log($"{Grounded}, {TimeSinceJump}");
    //    }
    //}

    private void OnTriggerExit(Collider other)
    {
        // Remove collider from grounding list
        int colliderID = other.gameObject.GetInstanceID();
        if (GroundingIDsTrig.Contains(colliderID))
        {
            GroundingIDsTrig.Remove(colliderID);
            if (GroundingIDsTrig.Count == 0)
            {
                //Grounded = false;
                GroundedTrig.State = false;
            }
        }
    }
    //private void OnCollisionExit(Collision collision)
    //{
    //    //if (collision.collider.CompareTag("Ground"))
    //    //{
    //    //    Grounded = false;
    //    //}

    //    // Remove collider from grounding list
    //    int colliderID = collision.gameObject.GetInstanceID();
    //    if (GroundingIDs.Contains(colliderID))
    //    {
    //        GroundingIDs.Remove(colliderID);
    //        if (GroundingIDs.Count == 0)
    //        {
    //            Grounded = false;
    //        }
    //    }
    //}
    private void OnCollisionExit(Collision collision)
    {
        //if (collision.collider.CompareTag("Ground"))
        //{
        //    Grounded = false;
        //}

        // Remove collider from grounding list
        int colliderID = collision.gameObject.GetInstanceID();
        if (GroundingIDsPhys.Contains(colliderID))
        {
            GroundingIDsPhys.Remove(colliderID);
            if (GroundingIDsPhys.Count == 0)
            {
                GroundedPhys.State = false;
            }
        }
    }
}
