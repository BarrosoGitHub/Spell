using UnityEngine;
using UnityEngine.UI;

public sealed class HealthBar : MonoBehaviour
{
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Image trailingImage;
    [SerializeField] private Image foregroundImage;
    [SerializeField] private HealthBarData barData = new HealthBarData();
    public Controller controller;

    private readonly DelayedHealthBarTracker tracker = new DelayedHealthBarTracker();
    private BuffBadgeRow badges;
    private Entity boundEntity;
    private Camera targetCamera;
    private float lastMaxHealth;

    private void Awake()
    {
        if (controller == null)
        {
            controller = GetComponentInParent<Controller>();
        }

        barData ??= new HealthBarData();
        targetCamera = Camera.main;
        ConfigureBarVisuals();
    }

    private void Start()
    {
        if (boundEntity == null)
        {
            BindEntity();
            SyncFromEntity();
        }
    }

    private void OnEnable()
    {
        if (targetCamera == null || !targetCamera.isActiveAndEnabled)
        {
            targetCamera = Camera.main;
        }

        BindEntity();
        SyncFromEntity();
    }

    private void Update()
    {
        if (boundEntity == null && controller != null && controller.entity != null)
        {
            BindEntity();
            SyncFromEntity();
        }

        if (boundEntity != null && boundEntity.stats != null &&
            !Mathf.Approximately(boundEntity.stats.MaxHealth, lastMaxHealth))
        {
            HandleHealthChanged(boundEntity.CurrentHealth);
        }

        if (tracker.Tick(Time.deltaTime, barData.followSpeedPerSecond))
        {
            ApplyFillAmounts();
        }
    }

    private void LateUpdate()
    {
        if (targetCamera == null || !targetCamera.isActiveAndEnabled)
        {
            targetCamera = Camera.main;
        }

        if (targetCamera != null)
        {
            transform.rotation = targetCamera.transform.rotation;
        }
    }

    private void OnDisable()
    {
        UnbindEntity();
        lastMaxHealth = 0f;
        tracker.Reset(1f);
        ApplyFillAmounts();
    }

    public void Bind(Controller target)
    {
        if (controller == target && boundEntity != null) return;

        UnbindEntity();
        controller = target;

        if (isActiveAndEnabled)
        {
            BindEntity();
            SyncFromEntity();
        }
    }

    public void SetCamera(Camera worldCamera)
    {
        targetCamera = worldCamera;
    }

    public void UpdateHealthBar(float currentHealth)
    {
        HandleHealthChanged(currentHealth);
    }

    private void ConfigureBarVisuals()
    {
        if (backgroundImage != null)
        {
            backgroundImage.color = barData.backgroundColor;
            backgroundImage.raycastTarget = false;
        }

        ConfigureFillImage(trailingImage, barData.trailingColor);
        ConfigureFillImage(foregroundImage, barData.foregroundColor);
    }

    private void BindEntity()
    {
        if (controller == null)
        {
            controller = GetComponentInParent<Controller>();
        }

        if (controller == null || controller.entity == null) return;
        if (boundEntity == controller.entity) return;

        UnbindEntity();
        boundEntity = controller.entity;
        boundEntity.OnHealthChanged += HandleHealthChanged;
        if (controller is EnemyController enemy)
        {
            badges ??= new BuffBadgeRow(transform, barData);
            badges.Bind(enemy);
        }
    }

    private void UnbindEntity()
    {
        if (boundEntity == null) return;

        boundEntity.OnHealthChanged -= HandleHealthChanged;
        badges?.Unbind();
        boundEntity = null;
    }

    private void SyncFromEntity()
    {
        if (boundEntity == null)
        {
            lastMaxHealth = 0f;
            tracker.Reset(1f);
            ApplyFillAmounts();
            return;
        }

        lastMaxHealth = boundEntity.stats != null ? boundEntity.stats.MaxHealth : 0f;
        tracker.Reset(ComputeNormalizedHealth(boundEntity, boundEntity.CurrentHealth));
        ApplyFillAmounts();
    }

    private void HandleHealthChanged(float currentHealth)
    {
        if (boundEntity == null) return;

        lastMaxHealth = boundEntity.stats != null ? boundEntity.stats.MaxHealth : 0f;
        float normalized = ComputeNormalizedHealth(boundEntity, currentHealth);
        if (tracker.SetTarget(normalized, barData.followDelaySeconds))
        {
            ApplyFillAmounts();
        }
    }

    private void ApplyFillAmounts()
    {
        if (foregroundImage != null)
        {
            foregroundImage.fillAmount = tracker.PrimaryFill;
        }

        if (trailingImage != null)
        {
            trailingImage.fillAmount = tracker.TrailingFill;
        }
    }

    private static void ConfigureFillImage(Image image, Color tint)
    {
        if (image == null) return;

        image.color = tint;
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = (int)Image.OriginHorizontal.Left;
        image.raycastTarget = false;
    }

    private static float ComputeNormalizedHealth(Entity entity, float currentHealth)
    {
        if (entity == null || entity.stats == null || entity.stats.MaxHealth <= 0f)
        {
            return 0f;
        }

        return Mathf.Clamp01(currentHealth / entity.stats.MaxHealth);
    }
}
