using System;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace TW.Character.Core
{

	[DisallowMultipleComponent]
	[RequireComponent(typeof(NavMeshAgent))]
	public class CharacterMotorAgent : MonoBehaviour
	{
		[System.Serializable]
		public class NavMeshArgsEvent : UnityEvent<NavMeshAgent, NavMeshLinkArgs> { }

		[SerializeField] bool correctOnCollision = true;

		[SerializeField] private float threshold = 0.05f;

		[SerializeField] private float _smoothRange = 0.2f;

		[SerializeField] private bool _checkMeshLink = true;
		public bool CheckMeshLink { get => _checkMeshLink; set => _checkMeshLink = value; }
		[field: SerializeField] public bool UseStopping { get; set; } = true;
		[field: SerializeField] public bool UseDampen { get; set; } = false;
		[SerializeField] private float _dampen = 0.1f;
		[SerializeField] private float _decelDampen = 0.03f;

		public UnityEvent onDesitnationReached = new();
		public NavMeshArgsEvent onMeshLink = new();
		public event Action OnNextDestination;
		public event Action OnDestination;

		private Vector3 _lastDestination;
		private bool _traveling = false;
		private bool _docking = false;
		private bool _offMesh = false;
		private float _desiredSpeed;
		private Vector3 _dampenVelocity;
		private Vector3 _velocity;

		NavMeshAgent _agent;
		CharacterMotorBase _characterMotor;
		Animator _animator;

		public float Threshold => threshold;

		public bool Docking
		{
			get => _docking;
			set
			{
				if (value == _docking) return;
				_docking = value;

			}
		}

		private void Awake()
		{
			if (TryGetComponent(out _agent))
			{
				_agent.updatePosition = false;
				_agent.updateRotation = false;
				//_speedCache = _agent.speed;
			}
			TryGetComponent(out _animator);
			if (TryGetComponent(out _characterMotor))
			{
				_characterMotor.Init();
			}
		}

		private void OnEnable()
		{
			if (!_agent)
				return;

			_agent.updatePosition = false;
			_agent.updateRotation = false;
			_agent.autoTraverseOffMeshLink = false;
			if (_characterMotor)
			{
				_characterMotor.CheckingWalls = false;
			}
		}

		private void OnDisable()
		{
			Docking = false;
			_traveling = false;
			_lastDestination = _agent.destination;
			ResetCharacter();
		}

		private void ResetCharacter()
		{
			_velocity = Vector3.zero;
			_dampenVelocity = Vector3.zero;
			_characterMotor.RotateDirection = transform.forward;
			_characterMotor.Move(Vector3.zero);
		}

		// Update is called once per frame
		void FixedUpdate()
		{
			if (!_agent || !_agent.enabled || !_agent.hasPath)
			{
				ResetCharacter();

				return;
			}
			bool ignoreDampen = false;
			var stopDis = _agent.radius;
			if (_agent.stoppingDistance > stopDis)
			{
				stopDis = _agent.stoppingDistance;
			}

			var moveValue = _agent.desiredVelocity;

			if (_agent.isOnOffMeshLink)
			{
				if (!_offMesh)
				{
					if (_checkMeshLink)
					{

						//_agent.ActivateCurrentOffMeshLink(true);
						//_agent.Raycast()
						//var offlink = _agent.navMeshOwner as OffMeshLink;
						//if (offlink)
						//{

						//	onMeshLink.Invoke(_agent, new NavMeshUtil.NavMeshLinkArgs(offlink));
						//}
						//else
						//{
						var navlink = _agent.navMeshOwner as NavMeshLink;

						if (navlink)
						{
							onMeshLink.Invoke(_agent, new NavMeshLinkArgs(navlink));
						}
						//}
						//WarpInPlace();
					}
					//_agent.speed = _speedCache / _offMeshSpeedMultiplier;
				}
				_offMesh = true;
				ignoreDampen = true;

				Vector3 endPos = _agent.currentOffMeshLinkData.endPos;

				var heading = endPos - transform.position;
				if (heading.magnitude <= 0.15f)
				{
					Debug.Log($"Off mesh end {heading.magnitude}");
				}

				//moveValue *= _offMeshSpeedMultiplier;

			}
			else if (_offMesh)
			{
				_offMesh = false;
				//_agent.speed = _speedCache;

				//_agent.ActivateCurrentOffMeshLink(false);
			}
			if (transform.position != _agent.nextPosition && !_agent.pathPending)
			{
				var nextDir = transform.position - _agent.nextPosition;
				_characterMotor.RotateDirection = nextDir.normalized;
			}

			//if (lastDestination != _agent.destination)
			if (_lastDestination != _agent.destination || _agent.pathPending)
			{
				_lastDestination = _agent.destination;
				_traveling = true;
				if (_agent.isOnOffMeshLink)
				{
					_agent.CompleteOffMeshLink();
				}
				OnNextDestination?.Invoke();
			}

			float range = _smoothRange + _agent.radius;
			if (UseStopping && _agent.remainingDistance < range)
			{
				float scale = Mathf.Clamp(_agent.remainingDistance / range, _characterMotor.IsStrafing ? 1f : 0.35f, 1f);
				moveValue = moveValue.normalized * scale;

			}


			if (!_agent.pathPending && _agent.remainingDistance <= stopDis)
			{
				ignoreDampen = true;

				if (_agent.remainingDistance < threshold)
				{

					moveValue = Vector3.zero;
					ignoreDampen = true;
					if (_traveling)
					{
						WarpInPlace();
						_lastDestination = _agent.destination;
						onDesitnationReached.Invoke();
						OnDestination?.Invoke();

						_traveling = false;
					}
					Docking = false;
				}
				else
				{
					Docking = true;
				}
			}
			else
			{
				if (_docking)
				{
					ignoreDampen = true;
				}
			}

			if (UseDampen && !ignoreDampen)
			{
				float dampen = moveValue.magnitude < _velocity.magnitude ? _decelDampen : _dampen;
				_velocity = Vector3.SmoothDamp(_velocity, moveValue, ref _dampenVelocity, dampen);
				moveValue = _velocity;
			}
			else
			{
				_velocity = moveValue;
			}
			UnityEngine.Profiling.Profiler.BeginSample("Drive Character");

			_characterMotor.Move(moveValue);
			UnityEngine.Profiling.Profiler.EndSample();

		}

		public void WarpInPlace()
		{
			if (!_agent)
				return;
			if (!_agent.Warp(transform.position))
			{
				if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 0.5f, NavMesh.AllAreas))
				{
					_agent.Warp(hit.position);
				}
			}
		}

		public void ResetAgentPosition()
		{
			_agent.nextPosition = transform.position;
		}

		private void OnAnimatorMove()
		{
			AnimatorMove(_animator);
		}

		public void AnimatorMove(Animator animator)
		{

			float delta = Time.deltaTime;
			if (delta <= 0)
			{
				return;
			}

			bool willMove = true;

			if (_agent && _agent.enabled)
			{
				_agent.velocity = animator.deltaPosition / delta;
				_desiredSpeed = Mathf.Max(_agent.velocity.magnitude, 1f);
				_agent.speed = _desiredSpeed;
				_agent.nextPosition = transform.position;
				if (_agent.isOnOffMeshLink)
				{

					Vector3 endPos = _agent.currentOffMeshLinkData.endPos;
					if (Vector3.Distance(transform.position, endPos) > Mathf.Abs(_agent.baseOffset))
					{
						willMove = false;
						_characterMotor.AnimatorMoveTowards(endPos, delta);

					}
					else
					{
						_agent.CompleteOffMeshLink();
					}
				}
			}

			if (willMove)
			{
				UnityEngine.Profiling.Profiler.BeginSample("Agent Animator Move");
				_characterMotor.AnimatorMove(delta);
				UnityEngine.Profiling.Profiler.EndSample();
			}

		}

		private void OnCollisionEnter(Collision collision)
		{
			if (!correctOnCollision || !_agent || !_agent.enabled || !_agent.hasPath)
				return;

			WarpInPlace();
		}

		public void ControllerColliderHit(ControllerColliderHit hit)
		{
			if (hit.normal == Vector3.up)
				return;

			if (!correctOnCollision || !_agent || !_agent.enabled)
				return;

			WarpInPlace();
		}

		public void ReceiveHit()
		{
			if (!correctOnCollision || !_agent || !_agent.enabled)
				return;

			WarpInPlace();
		}

		private void OnDrawGizmosSelected()
		{
			if (!_agent || !enabled || !_agent.hasPath)
			{
#if UNITY_EDITOR
				GUIStyle styleOff = new GUIStyle();
				styleOff.normal.textColor = Color.yellow;
				UnityEditor.Handles.Label(transform.position + (Vector3.up * 2), $"Unavailable", styleOff);

#endif
				return;
			}

			if (_agent.isOnOffMeshLink)
			{
				Gizmos.color = Color.red;
				Gizmos.DrawRay(_agent.currentOffMeshLinkData.startPos, Vector3.up);
				Gizmos.color = Color.green;
				Gizmos.DrawRay(_agent.currentOffMeshLinkData.endPos, Vector3.up);

				Gizmos.color = Color.blue;
			}
			else
			{
				Gizmos.color = Color.yellow;

			}
			var corners = _agent.path.corners;
			for (int i = 0; i < corners.Length; i++)
			{
				if (i + 1 < corners.Length)
				{
					Gizmos.DrawLine(corners[i], corners[i + 1]);
				}
			}

			Gizmos.color = Color.green;
			Gizmos.DrawRay(_agent.destination, Vector3.up * 2f);
			Gizmos.DrawRay(_agent.destination - Vector3.right * 0.5f, Vector3.right);
			Gizmos.DrawRay(_agent.destination - Vector3.forward * 0.5f, Vector3.forward);
#if UNITY_EDITOR
			GUIStyle style = new GUIStyle();
			style.normal.textColor = !_agent.hasPath ? Color.yellow : Color.blue;
			UnityEditor.Handles.Label(transform.position + (Vector3.up * 1.75f), $"{_agent.desiredVelocity} {_velocity}", style);
			style.normal.textColor = Color.green;
			UnityEditor.Handles.Label(_agent.destination + (Vector3.up * 2), $"{_agent.remainingDistance}", style);
#endif

		}

	}
}

