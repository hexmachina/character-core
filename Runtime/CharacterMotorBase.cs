using System.Collections;
using UnityEngine;

namespace TW.Character.Core
{

	[DisallowMultipleComponent]
	public abstract class CharacterMotorBase : MonoBehaviour
	{
		[SerializeField] protected Animator m_Animator;
		[SerializeField] protected float m_MovingTurnSpeed = 360;
		[SerializeField] protected float m_StationaryTurnSpeed = 180;
		[SerializeField] protected float m_JumpPower = 12f;
		[Range(1f, 4f), SerializeField] protected float m_GravityMultiplier = 2f;
		[SerializeField] protected float m_RunCycleLegOffset = 0.2f; //specific to the character in sample assets, will need to be modified to work with others
		[SerializeField, Range(0.1f, 1)] protected float m_MoveSpeedMultiplier = 1f;
		[SerializeField] protected float m_AnimSpeedMultiplier = 1f;
		[SerializeField] protected float crouchHeight = 1;
		[SerializeField] internal float colliderYOffset = 0.4f;
		[field: SerializeField] public bool CanRotate { get; set; } = true;
		[field: SerializeField] public bool IgnoreAnimTurn { get; set; } = false;
		[field: SerializeField] public bool ApplyStrafe { get; set; } = true;

		public LayerMask wallLayer = 1 << 0;
		[Tooltip("Layers that the character can walk on")]
		public LayerMask groundLayer = 1 << 0;
		[Tooltip("Distance to became not grounded")]
		public float groundMinDistance = 0.25f;
		public float groundMaxDistance = 0.5f;
		protected bool _lastGround;
		[SerializeField] protected CharacterAnimatorParameters animatorParameters;

		[SerializeField] protected float m_sprintOffset, _initialSprintOffset = 0.5f;
		[SerializeField] protected float _sprintDampen = 0.2f;

		public float MoveSpeedMultiplier
		{
			get => m_MoveSpeedMultiplier;
			set
			{
				if (value != m_MoveSpeedMultiplier)
					m_MoveSpeedMultiplier = Mathf.Clamp(value, 0.1f, 1f);

			}
		}

		[SerializeField] internal bool _isStrafing;
		public bool IsStrafing
		{
			get => _strafeStack > 0;
			set
			{
				if (_isStrafing != value)
				{
					_isStrafing = value;
					if (_isStrafing)
					{
						IncrementStrafe();

					}
					else
					{
						DecrementStrafe();
					}
				}
			}
		}

		[SerializeField, Min(0)] private int _strafeStack = 0;
		public int StrafeStack => _strafeStack;

		protected bool m_Sprinting;

		[field: SerializeField] public bool CanReceiveImpact { get; set; } = true;

		[field: SerializeField] public bool CheckingWalls { get; set; }

		[SerializeField] protected float m_GroundCheckDistance = 0.1f;
		protected float m_OrigGroundCheckDistance;

		internal float groundDistance;

		protected float _currentGravity;
		//public float maxGravity = -1;

		protected bool _initialize = false;
		protected float standingHeight;
		protected const float k_Half = 0.5f;
		protected float m_TurnAmount;
		protected float m_ForwardAmount;
		protected Vector3 m_GroundNormal;
		protected float m_CapsuleHeight;
		protected Vector3 m_CapsuleCenter;
		protected float _CapsuleRadius;
		protected Vector3 relativeVelocity;

		protected bool m_Crouching;
		protected float smooth = 6;
		protected float sprintSmooth;
		protected float forwardRaw;
		protected float sprintWeight;

		protected float lastMoveZ;
		protected Vector3 lastPos;
		float turnRaw;

		protected Vector3 _impactNormal;
		protected Vector3 impact = Vector3.zero;
		protected bool _impactState;

		public float SprintOffset { get => m_sprintOffset; set { m_sprintOffset = value; } }
		public bool IsSprinting { get => m_Sprinting; set => m_Sprinting = value; }

		public abstract bool IsGrounded { get; }
		public abstract bool IsImpacted { get; }
		public float CurrentGravity => _currentGravity;
		public Vector3 RotateDirection { get; set; }

		public virtual void Init()
		{
			if (_initialize)
				return;

			_initialize = true;
			//m_Animator = GetComponent<Animator>();
			//_initialSprintOffset = m_sprintOffset;
			m_OrigGroundCheckDistance = m_GroundCheckDistance;
		}

		public void IncrementStrafe()
		{
			_strafeStack++;
		}

		public void DecrementStrafe()
		{
			_strafeStack--;
			if (_strafeStack < 0)
			{
				_strafeStack = 0;
			}
		}

		public void RestoreSprintOffset()
		{
			m_sprintOffset = _initialSprintOffset;
		}

		public void NormalizeMoveSpeed()
		{
			m_MoveSpeedMultiplier = 1;
		}

		public void SetStrafingParameter(bool value)
		{
			_isStrafing = value;
		}

		public virtual void Sprint(bool value)
		{
			m_Sprinting = value;

		}

		public void ToggleCrouch()
		{
			//m_Crouching = !m_Crouching;
			Crouch(!m_Crouching);
		}

		public virtual void Move(Vector3 move)
		{
			// convert the world relative moveInput vector into a local-relative
			// turn amount and forward amount required to head in the desired
			// direction.
			var delta = Time.fixedDeltaTime;
			var moveRaw = move;
			//if (impact.magnitude > move.magnitude)
			//{
			//	move = impact;
			//	//Debug.Log(move);
			//	strafeOverride = true;
			//}
			//else
			//{
			//	strafeOverride = false;
			//}
			bool impactValue = Impacted();
			if (impactValue != _impactState)
			{
				_impactState = impactValue;
				if (_impactState)
				{
					IncrementStrafe();
				}
				else
				{
					DecrementStrafe();
				}
			}
			if (_impactState)
			{
				move += impact;

			}

			if (move.magnitude > 1f) move.Normalize();
			move = transform.InverseTransformDirection(move);

			turnRaw = move.x;
			//CheckGroundStatus();
			CheckGround(delta);
			//move = Vector3.ProjectOnPlane(move, m_GroundNormal);
			m_TurnAmount = Mathf.Atan2(move.x, move.z);
			//smoothVelocity = Vector3.Lerp(smoothVelocity, move, smooth * Time.deltaTime);
			//m_TurnAmount = Mathf.Atan2(smoothVelocity.x, smoothVelocity.z);
			bool hitWall = false;
			if (CheckingWalls)
			{
				hitWall = CheckWall(ref move, moveRaw, delta);

			}

			bool sprintAcc = m_Sprinting && !hitWall;
			if (sprintAcc)
			{
				sprintAcc = _strafeStack > 0 ? Mathf.Abs(move.z) + Mathf.Abs(move.x) > 0.75 : move.z != 0 && (Mathf.Abs(move.x) > 0.7f || move.z > 0.7f);

			}
			float target = sprintAcc ? m_sprintOffset : 0f;
			sprintSmooth = Mathf.SmoothDamp(sprintSmooth, target, ref sprintWeight, _sprintDampen);

			forwardRaw = move.z;

			m_ForwardAmount = move.z + sprintSmooth;
			//m_ForwardAmount = m_Sprinting && move.z > 0 ? move.z + sprintSmooth : move.z;
			//m_ForwardAmount = m_Sprinting && smoothVelocity.z > 0 ? smoothVelocity.z + m_sprintOffset : smoothVelocity.z;

			relativeVelocity = move;

			CalculateGravity(delta);

			// send input and other state parameters to the animator
			UpdateAnimator(move);

			//UpdateImpact(delta);
		}


		protected void UpdateAnimator(Vector3 move)
		{
			if (!m_Animator || !m_Animator.enabled) return;
			//Debug.Log(m_ForwardAmount);
			// update the animator parameters
			var delta = Time.deltaTime;

			m_Animator.SetBool(animatorParameters.IsCrouching, m_Crouching);
			m_Animator.SetBool(animatorParameters.IsSprinting, m_Sprinting);
			m_Animator.SetBool(animatorParameters.IsGrounded, IsGrounded);
			m_Animator.SetFloat(animatorParameters.GroundDistance, groundDistance);
			bool strafe = _strafeStack > 0;
			//bool strafe = strafeOverride || docking ? true : _isStrafing;
			if (ApplyStrafe)
			{
				m_Animator.SetBool(animatorParameters.IsStrafing, strafe);

			}

			//var strafe = m_Animator.GetBool(animatorParameters.IsStrafing);
			if (strafe)
			{
				//m_Animator.SetFloat(animatorParameters.InputMagnitude, m_ForwardAmount, 0.1f, Time.deltaTime);
				//var forward = Mathf.Max(move.magnitude, 0.7f);
				m_Animator.SetFloat(animatorParameters.InputMagnitude, move.magnitude + sprintSmooth, 0.1f, delta);
				m_Animator.SetFloat(animatorParameters.InputVertical, forwardRaw, 0.1f, delta);
				if (!IgnoreAnimTurn)
				{
					m_Animator.SetFloat(animatorParameters.InputHorizontal, turnRaw, 0.1f, delta);

				}

			}
			else
			{
				m_Animator.SetFloat(animatorParameters.InputMagnitude, m_ForwardAmount, 0.1f, delta);
				m_Animator.SetFloat(animatorParameters.InputVertical, 0);
				if (!IgnoreAnimTurn)
				{
					m_Animator.SetFloat(animatorParameters.InputHorizontal, m_TurnAmount, 0.1f, delta);
				}

			}

			// the anim speed multiplier allows the overall speed of walking/running to be tweaked in the inspector,
			// which affects the movement speed because of the root motion.
			if (IsGrounded && move.magnitude > 0)
			{
				m_Animator.speed = m_AnimSpeedMultiplier;
			}
			else
			{
				// don't use that while airborne
				m_Animator.speed = 1;
			}
		}

		public void ResetSprintSmoothing()
		{
			sprintSmooth = 0;
		}

		public void ClearAnimatorMotion()
		{
			m_Animator.SetFloat(animatorParameters.InputMagnitude, 0);
			m_Animator.SetFloat(animatorParameters.InputVertical, 0);
			m_Animator.SetFloat(animatorParameters.InputHorizontal, 0);

		}

		public void Warp(Vector3 position, Quaternion rotation)
		{
			ClearAnimatorMotion();
			transform.SetPositionAndRotation(position, rotation);
		}

		public void WindDownMotion()
		{
			if (HasMotion())
			{
				StartCoroutine(StoppingMotion());
			}
		}

		private bool HasMotion()
		{
			float value = 0;
			value += Mathf.Abs(m_Animator.GetFloat(animatorParameters.InputMagnitude));
			value += Mathf.Abs(m_Animator.GetFloat(animatorParameters.InputVertical));
			value += Mathf.Abs(m_Animator.GetFloat(animatorParameters.InputHorizontal));
			return value > 0.01f;
		}

		private IEnumerator StoppingMotion()
		{
			var wait = new WaitForFixedUpdate();
			while (HasMotion())
			{
				var delta = Time.fixedDeltaTime;

				m_Animator.SetFloat(animatorParameters.InputMagnitude, 0, 0.1f, delta);
				m_Animator.SetFloat(animatorParameters.InputVertical, 0, 0.1f, delta);
				m_Animator.SetFloat(animatorParameters.InputHorizontal, 0, 0.1f, delta);
				yield return wait;
			}

			ClearAnimatorMotion();
		}

		protected void ApplyExtraTurnRotation()
		{
			// help the character turn faster (this is in addition to root rotation in the animation)
			float turnSpeed = Mathf.Lerp(m_StationaryTurnSpeed, m_MovingTurnSpeed, m_ForwardAmount);
			transform.Rotate(0, m_TurnAmount * turnSpeed * Time.deltaTime, 0);
		}

		protected virtual void RotateToDirection(Vector3 direction, float rotationSpeed)
		{
			if (!IsGrounded) return;
			direction.y = 0f;
			Vector3 desiredForward = Vector3.RotateTowards(transform.forward, direction.normalized, rotationSpeed * Time.deltaTime, 0.1f);
			Quaternion _newRotation = Quaternion.LookRotation(desiredForward);
			transform.rotation = _newRotation;
		}

		protected virtual void CheckGround(float deltaTime)
		{
			CheckGroundDistance();
		}

		protected virtual void CalculateGravity(float deltaTime)
		{
			if (IsGrounded)
			{
				_currentGravity = Physics.gravity.y * deltaTime * deltaTime;
			}
			else
			{
				_currentGravity += Physics.gravity.y * deltaTime * deltaTime;

			}
			_lastGround = IsGrounded;

		}

		public void AnimatorMove(float delta, bool applyGravity = true)
		{
			if (delta <= 0)
				return;
			if (CanRotate)
			{
				if (_strafeStack > 0 && !Impacted())
				{
					RotateToDirection(RotateDirection, m_MovingTurnSpeed);

				}
				else
				{
					ApplyExtraTurnRotation();
				}
			}

			Vector3 v = m_Animator.deltaPosition * m_MoveSpeedMultiplier;

			if (applyGravity)
			{
				v.y = _currentGravity;

			}

			MoveInternal(v);
		}

		public Vector3 AnimatorMoveTowards(Vector3 destination, float delta, bool applyGravity = true)
		{
			if (delta <= 0)
				return Vector3.zero;
			if (CanRotate)
			{
				if (_strafeStack > 0)
				{
					RotateToDirection(RotateDirection, m_MovingTurnSpeed);
				}
				else
				{
					ApplyExtraTurnRotation();
				}
			}

			var pos = transform.position;
			var next = Vector3.MoveTowards(pos, destination, m_Animator.deltaPosition.magnitude);
			Vector3 v = next - pos;
			//Vector3 v = m_Animator.deltaPosition * m_MoveSpeedMultiplier;

			if (applyGravity)
			{
				v.y = _currentGravity;

			}

			MoveInternal(v);
			return v;
		}


		public void AnimatorMoveNoRotate(float delta, bool applyGravity = true)
		{
			Vector3 v = m_Animator.deltaPosition * m_MoveSpeedMultiplier;

			if (applyGravity)
			{
				v.y += _currentGravity;

			}

			MoveInternal(v);
		}

		protected abstract bool CheckWall(ref Vector3 move, Vector3 raw, float delta);

		public abstract void Crouch(bool value);

		protected abstract void CheckGroundDistance();

		protected abstract void MoveInternal(Vector3 value);

		public abstract bool Impacted();
		public abstract void ClearImpact();

		protected abstract void UpdateImpact(float delta);

	}
}

