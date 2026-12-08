using System;
using UnityEngine;

[Serializable]
public sealed class PlayerAnimationData
{
    [Header("Body follow and tilt")]
    [Min(0f)] public float positionFollowSpeed = 12f;
    [Min(0f)] public float rotationFollowSpeed = 7f;
    public float accelerationTiltStrength = 0.12f;
    [Min(0f)] public float maxTiltAngle = 12f;
    [Min(0f)] public float tiltResponseSpeed = 4f;
    public float heightOffset = 1f;

    [Header("Strafe locomotion")]
    [Min(0.1f)] public float strafeReferenceSpeed = 2.2f;
    [Min(0f)] public float strafeDampTime = 0.08f;
}
