using UnityEngine;
using UnityEngine.Rendering;

namespace Oarai.Character
{
    /// <summary>
    /// Animates the character. With an Animator (Speed / Grounded parameters) it drives that; otherwise it moves the
    /// model's joints procedurally (walk and run cycle, idle breathing), which is what the current original guest
    /// model uses. Joint names: Hips, Spine, Head, UpperArm.L/R, LowerArm.L/R, UpperLeg.L/R, LowerLeg.L/R.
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
            m_Speed = planarSpeed; m_Grounded = grounded;
            m_RunBlend = Mathf.MoveTowards(m_RunBlend, planarSpeed > runSpeed * 0.65f ? 1f : 0f, Time.deltaTime * 3f);
        }

        /// <summary>First person: the body is not drawn (it still casts its shadow).</summary>
        public void SetFirstPersonHidden(bool hidden)
        {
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
            Procedural(Time.deltaTime);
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
