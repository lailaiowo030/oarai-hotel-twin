using UnityEngine;
using UnityEngine.Rendering;

namespace Oarai.Character
{
    /// <summary>
    /// Animates the character. With an Animator (Speed / Grounded parameters) it drives that; otherwise it moves the
    /// model's parts procedurally. Two rigs are understood:
    ///  • the original yukata guest (Up, Skirt, Head, Arm.L/R, Foot.L/R) – the same walk / idle motion as the 3D map;
    ///  • the jointed stand-in (Hips, Spine, Head, UpperArm.L/R, LowerArm.L/R, UpperLeg.L/R, LowerLeg.L/R).
    /// </summary>
    [AddComponentMenu("Oarai/Character/Character Animation")]
    public class CharacterAnimation : MonoBehaviour
    {
        [SerializeField] Transform m_Model;
        [SerializeField] float m_StrideLength = 1.25f;
        [SerializeField] float m_WalkSwing = 26f;
        [SerializeField] float m_RunSwing = 42f;

        Animator m_Animator;
        Transform m_Hips, m_Spine, m_Head, m_ArmL, m_ArmR, m_ForeL, m_ForeR, m_LegL, m_LegR, m_ShinL, m_ShinR;
        Quaternion[] m_Rest;
        Transform[] m_Joints;
        Vector3 m_HipsRest;
        float m_Phase, m_Speed, m_RunBlend, m_IdleTime;
        bool m_Grounded = true;
        Renderer[] m_Renderers;

        // yukata guest rig
        bool m_Guest;
        Transform m_Up, m_Skirt, m_GHead, m_GArmL, m_GArmR, m_FootL, m_FootR;
        Vector3 m_UpPos, m_FootLPos, m_FootRPos;
        Quaternion m_UpRot, m_SkirtRot, m_GHeadRot, m_GArmLRot, m_GArmRRot, m_FootLRot, m_FootRRot;
        float m_Amount, m_RunSpeed = 4.6f;
        static readonly int s_SpeedId = Animator.StringToHash("Speed");
        static readonly int s_GroundedId = Animator.StringToHash("Grounded");

        public Transform Model => m_Model;

        void Awake()
        {
            if (m_Model == null) m_Model = transform.Find("Model");
            if (m_Model == null) m_Model = CharacterModelFactory.CreatePlaceholder(transform).transform;
            m_Animator = m_Model.GetComponentInChildren<Animator>();
            if (m_Animator != null && m_Animator.runtimeAnimatorController == null) m_Animator = null;
            m_Renderers = m_Model.GetComponentsInChildren<Renderer>(true);
            m_Up = Find("Up");
            if (m_Up != null)
            {
                m_Guest = true;
                m_Skirt = Find("Skirt"); m_GHead = Find("Head"); m_GArmL = Find("Arm.L"); m_GArmR = Find("Arm.R"); m_FootL = Find("Foot.L"); m_FootR = Find("Foot.R");
                m_UpPos = m_Up.localPosition; m_UpRot = m_Up.localRotation;
                if (m_Skirt) m_SkirtRot = m_Skirt.localRotation;
                if (m_GHead) m_GHeadRot = m_GHead.localRotation;
                if (m_GArmL) m_GArmLRot = m_GArmL.localRotation;
                if (m_GArmR) m_GArmRRot = m_GArmR.localRotation;
                if (m_FootL) { m_FootLPos = m_FootL.localPosition; m_FootLRot = m_FootL.localRotation; }
                if (m_FootR) { m_FootRPos = m_FootR.localPosition; m_FootRRot = m_FootR.localRotation; }
                return;
            }
            m_Hips = Find("Hips"); m_Spine = Find("Spine"); m_Head = Find("Head");
            m_ArmL = Find("UpperArm.L"); m_ArmR = Find("UpperArm.R"); m_ForeL = Find("LowerArm.L"); m_ForeR = Find("LowerArm.R");
            m_LegL = Find("UpperLeg.L"); m_LegR = Find("UpperLeg.R"); m_ShinL = Find("LowerLeg.L"); m_ShinR = Find("LowerLeg.R");
            m_Joints = new[] { m_Hips, m_Spine, m_Head, m_ArmL, m_ArmR, m_ForeL, m_ForeR, m_LegL, m_LegR, m_ShinL, m_ShinR };
            m_Rest = new Quaternion[m_Joints.Length];
            for (int i = 0; i < m_Joints.Length; i++) if (m_Joints[i] != null) m_Rest[i] = m_Joints[i].localRotation;
            if (m_Hips != null) m_HipsRest = m_Hips.localPosition;
        }

        Transform Find(string jointName)
        {
            foreach (var t in m_Model.GetComponentsInChildren<Transform>(true))
                if (t.name == jointName || t.name.EndsWith(":" + jointName)) return t;
            return null;
        }

        public void SetMotion(float planarSpeed, bool grounded, float runSpeed)
        {
            m_Speed = planarSpeed; m_Grounded = grounded; m_RunSpeed = Mathf.Max(1f, runSpeed);
            m_RunBlend = Mathf.MoveTowards(m_RunBlend, planarSpeed > runSpeed * 0.65f ? 1f : 0f, Time.deltaTime * 3f);
        }

        /// <summary>First person: the body is not drawn (it still casts its shadow).</summary>
        public void SetFirstPersonHidden(bool hidden)
        {
            if (m_Renderers == null) return;
            foreach (var r in m_Renderers)
                if (r != null) r.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        void LateUpdate()
        {
            if (m_Animator != null)
            {
                m_Animator.SetFloat(s_SpeedId, m_Speed);
                m_Animator.SetBool(s_GroundedId, m_Grounded);
                return;
            }
            if (m_Guest) GuestPose(Time.deltaTime); else Procedural(Time.deltaTime);
        }

        /// <summary>
        /// The yukata guest's motion, ported from the 3D map (move: 0 standing, 1 walking, 1.6 running). Angles are in
        /// radians as in the map; Y and Z rotations change sign because Unity's axes are left-handed.
        /// </summary>
        void GuestPose(float dt)
        {
            float walk = m_RunSpeed * 0.435f;
            float move = Mathf.Clamp01(m_Speed / Mathf.Max(0.1f, walk)) + 0.6f * Mathf.Clamp01((m_Speed - walk) / Mathf.Max(0.1f, m_RunSpeed - walk));
            if (!m_Grounded) move = Mathf.Min(move, 0.4f);
            m_Amount += (move - m_Amount) * (1f - Mathf.Exp(-dt * 9f));
            float cycle = Mathf.Lerp(1.1f, 1.9f, Mathf.Clamp01(m_Amount - 1f) / 0.6f);
            m_Phase += dt * m_Speed / cycle * Mathf.PI * 2f;
            m_IdleTime += dt;
            float a = m_Amount, s = Mathf.Sin(m_Phase), c = Mathf.Cos(m_Phase), t = m_IdleTime;
            const float D = Mathf.Rad2Deg;
            if (m_FootR) { m_FootR.localPosition = m_FootRPos + new Vector3(0f, Mathf.Max(0f, c) * 0.055f * a, 0.135f * a * s); m_FootR.localRotation = m_FootRRot * Quaternion.Euler(-0.28f * a * s * D, 0f, 0f); }
            if (m_FootL) { m_FootL.localPosition = m_FootLPos + new Vector3(0f, Mathf.Max(0f, -c) * 0.055f * a, -0.135f * a * s); m_FootL.localRotation = m_FootLRot * Quaternion.Euler(0.28f * a * s * D, 0f, 0f); }
            if (m_GArmR) m_GArmR.localRotation = m_GArmRRot * Quaternion.Euler(0.5f * a * s * D, 0f, 0f);
            if (m_GArmL) m_GArmL.localRotation = m_GArmLRot * Quaternion.Euler(-0.5f * a * s * D, 0f, 0f);
            float idle = 1f - Mathf.Min(1f, a);
            m_Up.localPosition = m_UpPos + new Vector3(0f, Mathf.Abs(s) * 0.02f * a + idle * 0.004f * Mathf.Sin(t * 1.7f), 0f);
            m_Up.localRotation = m_UpRot * Quaternion.Euler((0.055f * a + (a > 1f ? (a - 1f) * 0.12f : 0f)) * D, s * 0.07f * a * D, -s * 0.03f * a * D);
            if (m_Skirt) m_Skirt.localRotation = m_SkirtRot * Quaternion.Euler(0f, -s * 0.05f * a * D, 0f);
            if (m_GHead) m_GHead.localRotation = m_GHeadRot * Quaternion.Euler((idle * 0.03f * Mathf.Sin(t * 0.31f) - 0.03f * a) * D, -(s * 0.05f * a + idle * 0.16f * Mathf.Sin(t * 0.43f)) * D, 0f);
        }

        void Procedural(float dt)
        {
            float moving = Mathf.Clamp01(m_Speed / 0.6f);
            m_Phase += dt * m_Speed / Mathf.Max(0.3f, m_StrideLength) * Mathf.PI * 2f * 0.5f;
            m_IdleTime += dt;
            float swing = Mathf.Lerp(m_WalkSwing, m_RunSwing, m_RunBlend) * moving;
            float s = Mathf.Sin(m_Phase), c = Mathf.Cos(m_Phase);
            float air = m_Grounded ? 0f : 1f;

            Rot(7, Quaternion.Euler(swing * s - 18f * air, 0f, 0f));          // left thigh
            Rot(8, Quaternion.Euler(-swing * s + 10f * air, 0f, 0f));         // right thigh
            Rot(9, Quaternion.Euler(Mathf.Max(0f, -c) * swing * 1.3f + 22f * air, 0f, 0f));  // left knee
            Rot(10, Quaternion.Euler(Mathf.Max(0f, c) * swing * 1.3f + 12f * air, 0f, 0f));  // right knee
            Rot(3, Quaternion.Euler(-swing * 0.8f * s, 0f, 0f));              // left arm
            Rot(4, Quaternion.Euler(swing * 0.8f * s, 0f, 0f));               // right arm
            Rot(5, Quaternion.Euler(-12f - 20f * m_RunBlend * moving, 0f, 0f));
            Rot(6, Quaternion.Euler(-12f - 20f * m_RunBlend * moving, 0f, 0f));
            float breathe = Mathf.Sin(m_IdleTime * 1.6f) * (1f - moving);
            Rot(1, Quaternion.Euler(4f * m_RunBlend * moving + breathe * 1.2f, swing * 0.15f * s, 0f));
            Rot(2, Quaternion.Euler(-2f * m_RunBlend * moving, -swing * 0.08f * s, 0f));
            if (m_Hips != null)
                m_Hips.localPosition = m_HipsRest + Vector3.up * (Mathf.Abs(c) * 0.035f * moving * (1f + m_RunBlend) + breathe * 0.004f);
        }

        void Rot(int i, Quaternion q)
        {
            var j = m_Joints[i];
            if (j != null) j.localRotation = m_Rest[i] * q;
        }
    }
}
