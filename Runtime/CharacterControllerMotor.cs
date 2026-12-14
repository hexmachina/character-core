using System;
using UnityEngine;

namespace TW.Character.Core
{

	[DisallowMultipleComponent]
	[RequireComponent(typeof(CharacterController))]
	public class CharacterControllerMotor : CharacterMotorBase
	{
		public float mass = 3;

		CharacterController m_character;
		private CollisionFlags m_CollisionFlags;

		public event Action<Collider> OnPushed;

		public float pushPower = 2f;

		private float _wallWeight;

#if UNITY_EDITOR
		private float veloY;
#endif

		public override void Init()
		{
			if (_initialize)
				return;

			_initialize = true;
			//m_Animator = GetComponent<Animator>();

			m_character = GetComponent<CharacterController>();
			m_CapsuleHeight = standingHeight = m_character.height;
			m_CapsuleCenter = m_character.center;
			m_CapsuleCenter.y = m_CapsuleHeight * k_Half + m_character.skinWidth;
			m_character.center = m_CapsuleCenter;
			_CapsuleRadius = m_character.radius;
			m_OrigGroundCheckDistance = m_GroundCheckDistance;
			lastPos = transform.position;
		}

		public override void Crouch(bool value)
		{
			var crouchConditions = IsGrounded;
			if (value && crouchConditions)
			{
				m_Crouching = !m_Crouching;
				if (m_Crouching)
				{
					m_character.height = crouchHeight;
					m_CapsuleHeight = crouchHeight;
					var center = m_character.center;
					center.y = crouchHeight * k_Half + m_character.skinWidth;// + colliderYOffset;
					m_character.center = center;

				}
			}
			else if (m_Crouching)
			{
				m_Crouching = false;
				m_character.height = standingHeight;
				m_CapsuleHeight = standingHeight;
				var center = m_character.center;
				center.y = standingHeight * k_Half + m_character.skinWidth;// + colliderYOffset;
				m_character.center = center;
			}
		}

		public void ModifyCharacterController(CharacterControllerModifier modifier)
		{

			modifier.Modify(m_character);
		}

		public void RestoreCharacterController()
		{

			if (m_Crouching)
			{
				m_character.height = crouchHeight;
				m_CapsuleHeight = crouchHeight;
				var center = m_character.center;
				center.y = crouchHeight * k_Half + m_character.skinWidth;// + colliderYOffset;
				m_character.center = center;

			}
			else
			{
				m_character.height = standingHeight;
				m_CapsuleHeight = standingHeight;
				var center = m_character.center;
				center.y = standingHeight * k_Half + m_character.skinWidth;// + colliderYOffset;
				m_character.center = center;

			}

		}

		protected override bool CheckWall(ref Vector3 move, Vector3 raw, float delta)
		{
			var pos = transform.position;
			//var heading = lastPos - pos;
			var heading = pos - lastPos;

			lastPos = pos;

			bool wall = false;


			var rad = m_character.radius * 0.8f;
			var y = ((m_CapsuleHeight - m_character.stepOffset) / 2 - rad) * 0.9f;
			if (Physics.CheckCapsule(transform.TransformPoint(m_CapsuleCenter + new Vector3(0, y, 0.2f)), transform.TransformPoint(m_CapsuleCenter + new Vector3(0, -y + m_character.stepOffset, 0.2f)), rad, wallLayer, QueryTriggerInteraction.Ignore))
			{
				wall = true;
			}

			if (wall)
			{
				//Debug.Log(dot);
				if (IsStrafing && Vector3.Dot(transform.forward, raw) < 0)
				{
					_wallWeight = 0;
					return false;
				}
				var velo = transform.InverseTransformDirection(heading);

				Debug.DrawRay(transform.TransformPoint(m_CapsuleCenter), velo.normalized * 3, Color.magenta, 0.5f);
				velo.y = 0;

				_wallWeight += delta;
				_wallWeight = Mathf.Clamp01(_wallWeight);
				move.z = 0;
				//move.z = Mathf.Lerp(velo.z, 0, _wallWeight);
			}
			else
			{
				_wallWeight -= delta;
				_wallWeight = Mathf.Clamp01(_wallWeight);
			}

			return wall;
		}

		void ScaleCapsuleForCrouching(bool crouch)
		{
			if (IsGrounded && crouch)
			{
				if (m_Crouching) return;
				m_character.height *= k_Half;
				m_character.center *= k_Half;
				//m_Crouching = true;
			}
			else
			{
				Ray crouchRay = new Ray(transform.position + Vector3.up * m_character.radius * k_Half, Vector3.up);
				float crouchRayLength = m_CapsuleHeight - m_character.radius * k_Half;
				if (Physics.SphereCast(crouchRay, m_character.radius * k_Half, crouchRayLength, Physics.AllLayers, QueryTriggerInteraction.Ignore))
				{
					m_Crouching = true;
					return;
				}
				m_character.height = m_CapsuleHeight;
				m_character.center = m_CapsuleCenter;
				//m_Crouching = false;
			}
		}

		void PreventStandingInLowHeadroom()
		{
			// prevent standing up in crouch-only zones
			if (!m_Crouching)
			{
				Ray crouchRay = new Ray(transform.position + Vector3.up * m_character.radius * k_Half, Vector3.up);
				float crouchRayLength = m_CapsuleHeight - m_character.radius * k_Half;
				if (Physics.SphereCast(crouchRay, m_character.radius * k_Half, crouchRayLength, Physics.AllLayers, QueryTriggerInteraction.Ignore))
				{
					//m_Crouching = true;
				}
			}
		}


		void HandleAirborneMovement()
		{
			// apply extra gravity from multiplier:
			Vector3 extraGravityForce = (Physics.gravity * m_GravityMultiplier) - Physics.gravity;
			//m_character.AddForce(extraGravityForce);

			m_GroundCheckDistance = m_character.velocity.y < 0 ? m_OrigGroundCheckDistance : 0.01f;
		}

		public void AnimateMovement(Animator animator)
		{
			AnimatorMove(Time.deltaTime);
		}

		protected override void MoveInternal(Vector3 value)
		{
#if UNITY_EDITOR
			veloY = value.y;
#endif
			UnityEngine.Profiling.Profiler.BeginSample("Move Character");
			m_CollisionFlags = m_character.Move(value);
			UpdateImpact(Time.deltaTime);
			UnityEngine.Profiling.Profiler.EndSample();

		}

		public override bool IsGrounded => m_character == null || m_character.isGrounded;

		public override bool IsImpacted => impact.magnitude > 0.01f;

		protected override void CheckGroundDistance()
		{
			if (m_character == null)
				return;

			if (m_character.isGrounded)
			{
				groundDistance = 0;
				return;
			}

			// radius of the SphereCast
			var dist = 10f;
			// ray for RayCast
			Ray ray2 = new Ray(transform.position + new Vector3(0, m_CapsuleHeight * k_Half, 0), Vector3.down);
			//Debug.DrawRay(transform.position + new Vector3(0, m_CapsuleHeight / 2, 0), Vector3.down * 10, Color.blue);
			// raycast for check the ground distance
			//if (Physics.SphereCast(transform.position, m_character.radius, Vector3.down, out groundHit, (m_CapsuleHeight / 2) + dist, groundLayer) && !groundHit.collider.isTrigger && groundHit.collider.transform.root != transform)
			if (Physics.Raycast(ray2, out RaycastHit groundHit, (m_CapsuleHeight * k_Half) + dist, groundLayer, QueryTriggerInteraction.Ignore) && groundHit.collider.transform.root != transform)
			{
				dist = transform.position.y - groundHit.point.y;
				m_GroundNormal = groundHit.normal;
			}
			// sphere cast around the base of the capsule to check the ground distance
			if (dist >= groundMinDistance)
			{
				float radius = m_character.radius * 0.9f;
				Vector3 pos = transform.position + Vector3.up * (m_character.radius);
				Ray ray = new Ray(pos, Vector3.down);
				if (Physics.SphereCast(ray, radius, out groundHit, m_character.radius + groundMaxDistance, groundLayer, QueryTriggerInteraction.Ignore))
				{
					Physics.Linecast(groundHit.point + (Vector3.up * 0.1f), groundHit.point + Vector3.down * 0.15f, out groundHit, groundLayer, QueryTriggerInteraction.Ignore);
					float newDist = transform.position.y - groundHit.point.y;
					if (dist > newDist) dist = newDist;
				}
			}
			groundDistance = Mathf.Round(dist);

		}

		protected override void UpdateImpact(float delta)
		{
			// impact vanishes to zero over time
			bool old = Impacted();
			impact = Vector3.Lerp(impact, Vector3.zero, 4f * delta);
			Debug.DrawRay(transform.position, impact, Color.yellow);
			if (impact.magnitude < 0.01f && old)
			{
				RotateDirection = transform.forward;
			}

		}

		public void AddImpact(Collider collider, Vector3 force)
		{
			if (!CanReceiveImpact)
			{
				return;
			}
			OnPushed?.Invoke(collider);
			var dir = force.normalized;
			//dir.y = 0.5f; // add some velocity upwards - it's cooler this way
			impact += dir * force.magnitude / mass;
			//_impactNormal = impact.normalized;
		}

		public override bool Impacted()
		{
			return impact.magnitude > 0.01f;
		}

		public void ControllerColliderHit(ControllerColliderHit hit)
		{

			// We dont want to push objects below us
			if (hit.moveDirection.y < -0.3f)
				return;

			//var chara = hit.collider as CharacterController;
			if (!Impacted() && hit.collider.gameObject.layer == gameObject.layer)
			{
				if (hit.collider.TryGetComponent(out CharacterControllerMotor motor))
				{
					Vector3 dir = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);

					motor.AddImpact(m_character, dir * pushPower);
				}
				if (hit.gameObject.TryGetComponent(out ControllerColliderHitListener listener))
				{
					listener.ReceiveHit(hit);
				}
			}

			Rigidbody body = hit.rigidbody;

			// no rigidbody
			if (body == null || body.isKinematic)
				return;

			// Calculate push direction from move direction,
			// we only push objects to the sides never up and down
			Vector3 pushDir = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);

			// If you know how fast your character is trying to move,
			// then you can also multiply the push velocity by that.

			// Apply the push
			body.linearVelocity = pushDir * pushPower;
		}
		public override void ClearImpact()
		{
			impact = Vector3.zero;
		}


		private void OnDrawGizmosSelected()
		{
			if (!m_character)
				return;
			Gizmos.color = Color.cyan;
			var rad = m_character.radius * 0.8f;
			var y = (m_CapsuleHeight * k_Half - rad) * 0.9f;
			Gizmos.DrawWireSphere(transform.TransformPoint(m_CapsuleCenter + new Vector3(0, y, 0.2f)), rad);
			Gizmos.DrawWireSphere(transform.TransformPoint(m_CapsuleCenter + new Vector3(0, -y + m_character.stepOffset, 0.2f)), rad);

			//#if UNITY_EDITOR
			//		UnityEditor.Handles.Label(transform.position + (Vector3.up * 2), $"{veloY}");
			//		GUIStyle style = new GUIStyle();
			//		style.normal.textColor = IsGrounded ? Color.green : Color.red;
			//		UnityEditor.Handles.Label(transform.position + (Vector3.up * 1.85f), $"{_currentGravity}", style);
			//#endif

		}

	}
}

