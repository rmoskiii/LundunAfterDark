using UnityEngine;

/// G8.4a Pass 1: the poses the pedestrians' animations don't have, made in code after the Animator each frame (the same
/// two-bone method as the hire-bike rider). Added to a pedestrian by NPCBrain when it first needs one.
///   Phone    a code-made phone (dark body, a lit screen that shows at night and in clips) in the right hand, raised in
///            front of the face, its back (the lens) pointed at what they're filming
///   Crouch   hips lowered, knees bent, a little hunched, both hands over the head
/// Both blend in and out over about a third of a second. Nothing is changed while the person is off screen (their
/// Animator is culled then, so a code pose would build up).
public class LundunBystanderPose : MonoBehaviour
{
    const float Blend = 3.2f;                       // per second
    const float CrouchDrop = 0.42f;                 // metres the hips come down

    bool phoneWanted, crouchWanted;
    float phoneW, crouchW;
    Vector3 look;
    Animator anim;
    Renderer body;
    Transform hips, spine, head, rUpper, rLower, rHand, lUpper, lLower, lHand, lThigh, lShin, lFoot, rThigh, rShin, rFoot;
    GameObject phone;
    bool ready;

    static Material phoneBody, phoneScreen;

    public void Phone(bool on) { phoneWanted = on; }
    public void Phone(bool on, Vector3 lookAt) { phoneWanted = on; look = lookAt; }
    public void Crouch(bool on) { crouchWanted = on; }
    public bool Busy { get { return phoneW > 0f || crouchW > 0f; } }

    void Setup()
    {
        ready = true;
        anim = GetComponentInChildren<Animator>();
        body = GetComponentInChildren<SkinnedMeshRenderer>();
        if (anim == null || !anim.isHuman) return;
        hips = anim.GetBoneTransform(HumanBodyBones.Hips); spine = anim.GetBoneTransform(HumanBodyBones.Spine); head = anim.GetBoneTransform(HumanBodyBones.Head);
        rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm); rLower = anim.GetBoneTransform(HumanBodyBones.RightLowerArm); rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
        lUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm); lLower = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm); lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
        lThigh = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg); lShin = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg); lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
        rThigh = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg); rShin = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg); rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
    }

    void OnDisable()
    {
        phoneWanted = crouchWanted = false; phoneW = crouchW = 0f;
        if (phone != null) phone.SetActive(false);
    }

    void LateUpdate()
    {
        if (!ready) Setup();
        float dt = Time.deltaTime;
        phoneW = Mathf.MoveTowards(phoneW, phoneWanted ? 1f : 0f, Blend * dt);
        crouchW = Mathf.MoveTowards(crouchW, crouchWanted ? 1f : 0f, Blend * dt);
        if (phone != null && phone.activeSelf != phoneW > 0.35f) phone.SetActive(phoneW > 0.35f);
        if (phoneW <= 0f && crouchW <= 0f) return;
        if (hips == null || head == null || body == null || !body.isVisible) return;           // culled: don't build a pose up

        Transform t = transform;
        if (crouchW > 0f)
        {
            Vector3 lAnkle = lFoot != null ? lFoot.position : Vector3.zero, rAnkle = rFoot != null ? rFoot.position : Vector3.zero;
            hips.position -= Vector3.up * (CrouchDrop * crouchW);
            if (spine != null) spine.rotation = Quaternion.AngleAxis(28f * crouchW, t.right) * spine.rotation;
            Vector3 knees = t.forward + t.up * 0.2f;
            if (lThigh != null && lShin != null && lFoot != null) TwoBone(lThigh, lShin, lFoot, lAnkle, knees - t.right * 0.2f, 1f);
            if (rThigh != null && rShin != null && rFoot != null) TwoBone(rThigh, rShin, rFoot, rAnkle, knees + t.right * 0.2f, 1f);
            Vector3 top = head.position + t.up * 0.1f;
            if (lUpper != null && lLower != null && lHand != null) TwoBone(lUpper, lLower, lHand, top - t.right * 0.09f, -t.right + t.forward * 0.5f, crouchW);
            if (rUpper != null && rLower != null && rHand != null) TwoBone(rUpper, rLower, rHand, top + t.right * 0.09f, t.right + t.forward * 0.5f, crouchW);
        }
        if (phoneW > 0f && crouchW < 0.5f && rUpper != null && rLower != null && rHand != null)
        {
            Vector3 aim = look - head.position; aim.y *= 0.4f;
            if (aim.sqrMagnitude < 0.01f) aim = t.forward;
            aim.Normalize();
            Vector3 hold = head.position + aim * 0.34f - t.up * 0.04f + t.right * 0.05f;
            TwoBone(rUpper, rLower, rHand, hold, -t.up + t.right * 0.8f, phoneW);
            if (phone == null) MakePhone();
            if (phone != null)
            {
                phone.transform.position = rHand.position + aim * 0.03f;
                phone.transform.rotation = Quaternion.LookRotation(aim, t.up);           // lens to the action, screen to them
            }
        }
    }

    void MakePhone()
    {
        if (phoneBody == null)
        {
            phoneBody = LundunMeshKit.Mat("PhoneBody", new Color(0.06f, 0.06f, 0.07f), 0.7f, Color.black);
            phoneScreen = LundunMeshKit.Mat("PhoneScreen", new Color(0.75f, 0.85f, 1f), 0.6f, new Color(0.9f, 1.05f, 1.3f));
        }
        phone = new GameObject("Phone");
        phone.transform.SetParent(transform, false);
        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(b.GetComponent<Collider>());
        b.transform.SetParent(phone.transform, false);
        b.transform.localScale = new Vector3(0.072f, 0.148f, 0.009f);
        b.GetComponent<Renderer>().sharedMaterial = phoneBody;
        GameObject s = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(s.GetComponent<Collider>());
        s.transform.SetParent(phone.transform, false);
        s.transform.localPosition = new Vector3(0f, 0f, -0.0052f);                  // the side facing them
        s.transform.localRotation = Quaternion.identity;                             // a quad faces -Z: towards them
        s.transform.localScale = new Vector3(0.064f, 0.138f, 1f);
        s.GetComponent<Renderer>().sharedMaterial = phoneScreen;
    }

    /// Two-bone reach (as LundunBike): upper → lower → end towards target, bending towards pole; w blends from the
    /// animated pose (0) to the full reach (1).
    static void TwoBone(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole, float w)
    {
        if (w <= 0f) return;
        target = Vector3.Lerp(end.position, target, w);
        Vector3 a = upper.position, m = lower.position, e = end.position;
        float la = (m - a).magnitude, lb = (e - m).magnitude;
        if (la < 1e-4f || lb < 1e-4f) return;
        Vector3 toT = target - a;
        float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(la - lb) + 0.001f, la + lb - 0.001f);
        Vector3 dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : (e - a).normalized;
        Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(m - a, dir);
        bend.Normalize();
        float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
        float ang = Mathf.Acos(cosA);
        Vector3 joint = a + dir * (Mathf.Cos(ang) * la) + bend * (Mathf.Sin(ang) * la);
        upper.rotation = Quaternion.FromToRotation(m - a, joint - a) * upper.rotation;
        m = lower.position; e = end.position;
        Vector3 endAt = a + dir * d;
        lower.rotation = Quaternion.FromToRotation(e - m, endAt - m) * lower.rotation;
    }
}
