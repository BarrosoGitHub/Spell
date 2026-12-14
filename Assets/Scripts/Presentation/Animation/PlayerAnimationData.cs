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

    [Header("Boxing attack mirroring")]
    [Min(1)] public int attackStateCount = 2;
    [Tooltip("Start the alternating punch cycle with the right hand.")]
    public bool startAttackWithRightHand = true;
    [Tooltip("Mirror the attack clip when punching with the right hand.")]
    public bool mirrorOnRightHand = true;

    [Header("Boxing attack speed")]
    [Tooltip("Base multiplier applied to attack animations before scaling by effective attack speed.")]
    [Min(0.01f)] public float attackAnimationSpeed = 1f;
}
