using UnityEngine;

namespace TW.Character.Core
{

	[DisallowMultipleComponent]
	[RequireComponent(typeof(Rigidbody))]
	[RequireComponent(typeof(CapsuleCollider))]
	[RequireComponent(typeof(Animator))]
	public class CharacterMotor : MonoBehaviour
	{

		[SerializeField] float m_MovingTurnSpeed = 360;
		[SerializeField] float m_StationaryTurnSpeed = 180;
		[SerializeField] float m_JumpPower = 12f;
		[Range(1f, 4f)][SerializeField] float m_GravityMultiplier = 2f;
		[SerializeField] float m_RunCycleLegOffset = 0.2f; //specific to the character in sample assets, will need to be modified to work with others
		[SerializeField] float m_MoveSpeedMultiplier = 1f;
		[SerializeField] float m_AnimSpeedMultiplier = 1f;
		[SerializeField] float m_sprintOffset = 0.5f;
		[SerializeField] float crouchHeight = 1;
		[SerializeField] internal float colliderYOffset = 0.4f;
		float standingHeight;
		[SerializeField] float m_GroundCheckDistance = 0.1f;
		[Tooltip("Layers that the character can walk on")]
		public LayerMask groundLayer = 1 << 0;
		[Tooltip("Distance to became not grounded")]
		public float groundMinDistance = 0.25f;
		public float groundMaxDistance = 0.5f;

		[SerializeField] CharacterAnimatorParameters animatorParameters;

		CapsuleCollider m_Capsule;
		Rigidbody m_Rigidbody;
		Animator m_Animator;

		bool _initialize = false;
		bool m_IsGrounded;
		float m_OrigGroundCheckDistance;
		const float k_Half = 0.5f;
		float m_TurnAmount;
		float m_ForwardAmount;
		Vector3 m_GroundNormal;
		float m_CapsuleHeight;
		Vector3 m_CapsuleCenter;
		Vector3 relativeVelocity;
		//Vector3 smoothVelocity;
		bool m_Crouching;
		bool m_Sprinting;
		float lastMoveZ;
		public Vector3 rotateDirection { get; set; }

		public bool isSprinting { get { return m_Sprinting; } set { m_Sprinting = value; } }

		[SerializeField] internal bool _isStrafing;
		public bool isStrafing { get { return _isStrafing; } set { _isStrafing = value; } }

		internal float groundDistance;
		//float smooth = 6;
		float sprintSmooth;
		float forwardRaw;
		float turnRaw;
		float sprintWeight;
		float wallWeight;

		Vector3 lastPos;
		public void Init()
		{
			if (_initialize)
				return;

			_initialize = true;
			m_Animator = GetComponent<Animator>();
			m_Rigidbody = GetComponent<Rigidbody>();
			m_Capsule = GetComponent<CapsuleCollider>();
			m_CapsuleHeight = standingHeight = m_Capsule.height;
			m_CapsuleCenter = m_Capsule.center;

			m_Rigidbody.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY | RigidbodyConstraints.FreezeRotationZ;
			m_OrigGroundCheckDistance = m_GroundCheckDistance;
			lastPos = transform.position;
		}


		public void Move(Vector3 move)
		{

			// convert the world relative moveInput vector into a local-relative
			// turn amount and forward amount required to head in the desired
			// direction.
			//var mv = move;
			var delta = Time.deltaTime;
			move = CheckWall(move, delta);

			if (move.magnitude > 1f) move.Normalize();
			move = transform.InverseTransformDirection(move);


			//CheckGroundStatus();
			turnRaw = move.x;
			CheckGround(delta);
			move = Vector3.ProjectOnPlane(move, m_GroundNormal);
			//smoothVelocity = Vector3.Lerp(smoothVelocity, move, smooth * Time.deltaTime);
			m_TurnAmount = Mathf.Atan2(move.x, move.z);
			//m_TurnAmount = Mathf.Atan2(smoothVelocity.x, smoothVelocity.z);

			float weight = 0;
			if (m_Sprinting && move.z != 0 && (move.z >= forwardRaw || move.z > 0.75f))
			{
				if (sprintWeight < 1f)
				{
					sprintWeight += delta;
				}
				weight = Mathf.Clamp01(sprintWeight / 0.5f);
			}
			else
			{
				if (sprintWeight > 0)
				{
					sprintWeight -= delta;
				}
				weight = Mathf.Clamp01(sprintWeight / 1f);
			}
			sprintSmooth = Mathf.Lerp(0, m_sprintOffset, weight);

			forwardRaw = move.z;

			m_ForwardAmount = move.z + sprintSmooth;
			//m_ForwardAmount = m_Sprinting && move.z > 0 ? move.z + sprintSmooth : move.z;
			//m_ForwardAmount = m_Sprinting && smoothVelocity.z > 0 ? smoothVelocity.z + m_sprintOffset : smoothVelocity.z;

			if (_isStrafing)
			{
				RotateToDirection(rotateDirection, m_MovingTurnSpeed);
			}
			else
			{
				ApplyExtraTurnRotation();
			}


			// control and velocity handling is different when grounded and airborne:
			//if (m_IsGrounded)
			//{
			//	HandleGroundedMovement(m_Crouching, false);
			//}
			//else
			//{
			//	HandleAirborneMovement();
			//}

			//ScaleCapsuleForCrouching(m_Crouching);
			//PreventStandingInLowHeadroom();

			relativeVelocity = move;

			// send input and other state parameters to the animator
			UpdateAnimator(move);
		}

		public void ToggleCrouch()
		{
			//m_Crouching = !m_Crouching;
			Crouch(!m_Crouching);
		}

		public virtual void Crouch(bool value)
		{
			var crouchConditions = m_IsGrounded;
			if (value && crouchConditions)
			{
				m_Crouching = !m_Crouching;
				if (m_Crouching)
				{
					m_Capsule.height = crouchHeight;
					m_CapsuleHeight = crouchHeight;
					var center = m_Capsule.center;
					center.y = (crouchHeight * 0.5f);// + colliderYOffset;
					m_Capsule.center = center;

				}
			}
			else if (m_Crouching)
			{
				m_Crouching = false;
				m_Capsule.height = standingHeight;
				m_CapsuleHeight = standingHeight;
				var center = m_Capsule.center;
				center.y = (standingHeight * 0.5f);// + colliderYOffset;
				m_Capsule.center = center;
			}
		}

		public virtual void RotateToDirection(Vector3 direction, float rotationSpeed)
		{
			if (!m_IsGrounded) return;
			direction.y = 0f;
			Vector3 desiredForward = Vector3.RotateTowards(transform.forward, direction.normalized, rotationSpeed * Time.deltaTime, 0.1f);
			Quaternion _newRotation = Quaternion.LookRotation(desiredForward);
			transform.rotation = _newRotation;
		}

		public virtual void Sprint(bool value)
		{
			m_Sprinting = value;

		}

		void ScaleCapsuleForCrouching(bool crouch)
		{
			if (m_IsGrounded && crouch)
			{
				if (m_Crouching) return;
				m_Capsule.height = m_Capsule.height / 2f;
				m_Capsule.center = m_Capsule.center / 2f;
				//m_Crouching = true;
			}
			else
			{
				Ray crouchRay = new Ray(m_Rigidbody.position + Vector3.up * m_Capsule.radius * k_Half, Vector3.up);
				float crouchRayLength = m_CapsuleHeight - m_Capsule.radius * k_Half;
				if (Physics.SphereCast(crouchRay, m_Capsule.radius * k_Half, crouchRayLength, Physics.AllLayers, QueryTriggerInteraction.Ignore))
				{
					m_Crouching = true;
					return;
				}
				m_Capsule.height = m_CapsuleHeight;
				m_Capsule.center = m_CapsuleCenter;
				//m_Crouching = false;
			}
		}

		void PreventStandingInLowHeadroom()
		{
			// prevent standing up in crouch-only zones
			if (!m_Crouching)
			{
				Ray crouchRay = new Ray(m_Rigidbody.position + Vector3.up * m_Capsule.radius * k_Half, Vector3.up);
				float crouchRayLength = m_CapsuleHeight - m_Capsule.radius * k_Half;
				if (Physics.SphereCast(crouchRay, m_Capsule.radius * k_Half, crouchRayLength, Physics.AllLayers, QueryTriggerInteraction.Ignore))
				{
					//m_Crouching = true;
				}
			}
		}


		void UpdateAnimator(Vector3 move)
		{
			if (!m_Animator || !m_Animator.enabled) return;

			// update the animator parameters
			m_Animator.SetBool(animatorParameters.IsCrouching, m_Crouching);
			m_Animator.SetBool(animatorParameters.IsSprinting, m_Sprinting);
			m_Animator.SetBool(animatorParameters.IsGrounded, m_IsGrounded);
			m_Animator.SetFloat(animatorParameters.GroundDistance, groundDistance);
			m_Animator.SetBool(animatorParameters.IsStrafing, _isStrafing);

			if (_isStrafing)
			{
				//m_Animator.SetFloat(animatorParameters.InputMagnitude, m_ForwardAmount, 0.1f, Time.deltaTime);
				m_Animator.SetFloat(animatorParameters.InputMagnitude, move.magnitude + sprintSmooth, 0.1f, Time.deltaTime);
				m_Animator.SetFloat(animatorParameters.InputVertical, forwardRaw, 0.1f, Time.deltaTime);
				m_Animator.SetFloat(animatorParameters.InputHorizontal, turnRaw, 0.1f, Time.deltaTime);

			}
			else
			{
				m_Animator.SetFloat(animatorParameters.InputMagnitude, m_ForwardAmount, 0.1f, Time.deltaTime);
				m_Animator.SetFloat(animatorParameters.InputHorizontal, m_TurnAmount, 0.1f, Time.deltaTime);

			}

			//if (!m_IsGrounded)
			//{
			//	m_Animator.SetFloat("Jump", m_Rigidbody.velocity.y);
			//}

			// calculate which leg is behind, so as to leave that leg trailing in the jump animation
			// (This code is reliant on the specific run cycle offset in our animations,
			// and assumes one leg passes the other at the normalized clip times of 0.0 and 0.5)
			float runCycle =
				Mathf.Repeat(
					m_Animator.GetCurrentAnimatorStateInfo(0).normalizedTime + m_RunCycleLegOffset, 1);
			float jumpLeg = (runCycle < k_Half ? 1 : -1) * m_ForwardAmount;

			//if (m_IsGrounded)
			//{
			//	m_Animator.SetFloat("JumpLeg", jumpLeg);
			//}

			// the anim speed multiplier allows the overall speed of walking/running to be tweaked in the inspector,
			// which affects the movement speed because of the root motion.
			if (m_IsGrounded && move.magnitude > 0)
			{
				m_Animator.speed = m_AnimSpeedMultiplier;
			}
			else
			{
				// don't use that while airborne
				m_Animator.speed = 1;
			}
			//Debug.Log($"there {m_Animator.GetFloat(animatorParameters.InputHorizontal)}");
		}


		public void SetStrafingParameter(bool value)
		{
			_isStrafing = value;
			m_Animator.SetBool(animatorParameters.IsStrafing, _isStrafing);

		}

		void HandleAirborneMovement()
		{
			// apply extra gravity from multiplier:
			Vector3 extraGravityForce = (Physics.gravity * m_GravityMultiplier) - Physics.gravity;
			m_Rigidbody.AddForce(extraGravityForce);

			m_GroundCheckDistance = m_Rigidbody.linearVelocity.y < 0 ? m_OrigGroundCheckDistance : 0.01f;
		}


		void HandleGroundedMovement(bool crouch, bool jump)
		{
			// check whether conditions are right to allow a jump:
			if (jump && !crouch && m_Animator.GetCurrentAnimatorStateInfo(0).IsName("Grounded"))
			{
				// jump!
				m_Rigidbody.linearVelocity = new Vector3(m_Rigidbody.linearVelocity.x, m_JumpPower, m_Rigidbody.linearVelocity.z);
				m_IsGrounded = false;
				//m_Animator.applyRootMotion = false;
				m_GroundCheckDistance = 0.1f;
			}
		}

		void ApplyExtraTurnRotation()
		{
			// help the character turn faster (this is in addition to root rotation in the animation)
			float turnSpeed = Mathf.Lerp(m_StationaryTurnSpeed, m_MovingTurnSpeed, m_ForwardAmount);
			transform.Rotate(0, m_TurnAmount * turnSpeed * Time.deltaTime, 0);
		}


		public void AnimatorMove(float delta)
		{
			if (m_IsGrounded && delta > 0)
			{
				Vector3 v = (m_Animator.deltaPosition * m_MoveSpeedMultiplier) / delta;
				//var pos = transform.position;
				//var velocity = lastPos - pos;
				//lastPos = pos;
				// we preserve the existing y part of the current velocity.
				v.y = m_Rigidbody.linearVelocity.y;
				//Debug.Log($"anim {v.magnitude} actual {velocity.magnitude}");
				m_Rigidbody.linearVelocity = v;
			}
		}

		private Vector3 CheckWall(Vector3 move, float delta)
		{
			var pos = transform.position;
			var velocity = (lastPos - pos) / delta;
			lastPos = pos;
			//Debug.Log($"{move.z} {lastMoveZ} {velocity.magnitude}");
			//Debug.Log(velocity.magnitude);
			//var veloz = Mathf.Abs(velocity.z);
			var result = move;
			var z = Mathf.Abs(move.z);
			var vz = Mathf.Abs(velocity.z);
			var mag = velocity.magnitude - vz;
			if (z > 0 && lastMoveZ > 0 && vz < 0.3f && vz > mag)
			{

				var rad = m_Capsule.radius * 0.8f;
				var y = (m_CapsuleHeight / 2 - rad) * 0.9f;

				if (Physics.CheckCapsule(transform.TransformPoint(m_CapsuleCenter + new Vector3(0, y, 0.1f)), transform.TransformPoint(m_CapsuleCenter + new Vector3(0, -y, 0.1f)), rad, groundLayer, QueryTriggerInteraction.Ignore))
				{
					//Debug.Log($"x:{velocity.x}, y:{velocity.y}, z:{velocity.z}");
					//Debug.Log("Hello");
					result = Vector3.zero;
				}
			}
			lastMoveZ = z;

			//Debug.Log(wallWeight);
			return result;
		}

		void CheckGroundStatus()
		{
			RaycastHit hitInfo;
#if UNITY_EDITOR
			// helper to visualise the ground check ray in the scene view
			Debug.DrawLine(transform.position + (Vector3.up * 0.2f), transform.position + (Vector3.up * 0.1f) + (Vector3.down * m_GroundCheckDistance));
#endif
			// 0.1f is a small offset to start the ray from inside the character
			// it is also good to note that the transform position in the sample assets is at the base of the character
			if (Physics.Raycast(transform.position + (Vector3.up * 0.2f), Vector3.down, out hitInfo, m_GroundCheckDistance, groundLayer, QueryTriggerInteraction.Ignore))
			{
				m_GroundNormal = hitInfo.normal;
				m_IsGrounded = true;
			}
			else
			{
				m_IsGrounded = false;
				m_GroundNormal = Vector3.up;
			}
		}

		protected virtual void CheckGround(float deltaTime)
		{
			CheckGroundDistance();
			//ControlMaterialPhysics();

			m_IsGrounded = groundDistance <= groundMinDistance;
		}

		protected virtual void CheckGroundDistance()
		{
			if (m_Capsule != null)
			{
				RaycastHit groundHit;
				// radius of the SphereCast
				float radius = m_Capsule.radius * 0.9f;
				var dist = 10f;
				// ray for RayCast
				Ray ray2 = new Ray(transform.position + new Vector3(0, m_CapsuleHeight / 2, 0), Vector3.down);
				// raycast for check the ground distance
				if (Physics.Raycast(ray2, out groundHit, (m_CapsuleHeight / 2) + dist, groundLayer) && !groundHit.collider.isTrigger && groundHit.collider.transform.root != transform)
				{
					dist = transform.position.y - groundHit.point.y;
					m_GroundNormal = groundHit.normal;
				}
				// sphere cast around the base of the capsule to check the ground distance
				if (dist >= groundMinDistance)
				{
					Vector3 pos = transform.position + Vector3.up * (m_Capsule.radius);
					Ray ray = new Ray(pos, -Vector3.up);
					if (Physics.SphereCast(ray, radius, out groundHit, m_Capsule.radius + groundMaxDistance, groundLayer) && !groundHit.collider.isTrigger)
					{
						Physics.Linecast(groundHit.point + (Vector3.up * 0.1f), groundHit.point + Vector3.down * 0.15f, out groundHit, groundLayer, QueryTriggerInteraction.Ignore);
						float newDist = transform.position.y - groundHit.point.y;
						if (dist > newDist) dist = newDist;
					}
				}
				groundDistance = (float)System.Math.Round(dist, 2);
			}
		}

		private void OnDrawGizmosSelected()
		{
			if (!m_Capsule)
				return;
			Gizmos.color = Color.cyan;
			var rad = m_Capsule.radius * 0.8f;
			var y = (m_CapsuleHeight / 2 - rad) * 0.9f;
			Gizmos.DrawWireSphere(transform.TransformPoint(m_CapsuleCenter + new Vector3(0, y, 0.1f)), rad);
			Gizmos.DrawWireSphere(transform.TransformPoint(m_CapsuleCenter + new Vector3(0, -y, 0.1f)), rad);
		}
	}
}

