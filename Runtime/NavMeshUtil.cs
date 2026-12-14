using Unity.AI.Navigation;
using UnityEngine;
namespace TW.Character.Core
{
	[System.Serializable]
	public struct NavMeshLinkArgs
	{
		public Vector3 start;
		public Vector3 end;
		public GameObject owner;
		public int area;


		public NavMeshLinkArgs(NavMeshLink link)
		{
			start = link.transform.TransformPoint(link.startPoint);
			end = link.transform.TransformPoint(link.endPoint);
			owner = link.gameObject;
			area = link.area;

		}

	}
}
