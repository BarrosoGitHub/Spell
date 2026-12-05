using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class CalculationHelper
{
    public static bool TryGetMouseAimPoint(Controller owner, Weapon weapon, Transform cam,
        LayerMask aimMask, out Vector3 aimPoint)
    {
        aimPoint = default;
        Camera aimCamera = cam != null ? cam.GetComponent<Camera>() : null;
        if (aimCamera == null) aimCamera = Camera.main;
        if (Mouse.current == null || aimCamera == null)
            return false;

        Vector2 cursor = Mouse.current.position.ReadValue();
        if (!aimCamera.pixelRect.Contains(cursor))
            return false;

        Ray cursorRay = aimCamera.ScreenPointToRay(cursor);
        float closestDistance = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(cursorRay, aimCamera.farClipPlane,
                     aimMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(owner.transform) ||
                hit.collider.transform.IsChildOf(weapon.transform) ||
                hit.collider.GetComponentInParent<Controller>() == owner)
                continue;

            if (hit.distance < closestDistance)
            {
                closestDistance = hit.distance;
                aimPoint = hit.point;
            }
        }

        if (!float.IsPositiveInfinity(closestDistance))
            return true;

        // Keep aiming into empty space at muzzle height when no surface is under the cursor.
        Plane aimPlane = new Plane(Vector3.up, weapon.transform.position);
        if (!aimPlane.Raycast(cursorRay, out float distance))
            return false;

        aimPoint = cursorRay.GetPoint(distance);
        return true;
    }

    public static float randomFloatBetween(float min, float max)
    {
        System.Random random = new System.Random();

        double val = random.NextDouble();

        return (float)(val * (max - min) + min);
    }

}
