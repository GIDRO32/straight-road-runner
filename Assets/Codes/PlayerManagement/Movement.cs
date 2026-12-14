using System.Collections;
using UnityEngine;

/// <summary>
/// Default character controller. For a character with a unique moveset, create a subclass
/// (e.g. NinjaMovement : Movement), override the virtual methods and put it on that character's prefab.
/// </summary>
public class Movement : MonoBehaviour
{
    [Header("Movement Settings")]
    public float runSpeed = 7f;
    protected float jumpHeight = 10f;
    protected float superRunSpeed = 15f;

    [Header("Components")]
    public Rigidbody2D rb;
    public Collider2D capsule;
    public Animator animator;
    public BoxCollider2D playerCollider;
    // ✅ Updated SuperRun structure
    public GameObject superRunObject; // Parent empty object
    public TrailRenderer superRunTrail;
    public ParticleSystem superRunParticles;

    [Header("Particle Effects")]
    public ParticleSystem landingParticles;
    public ParticleSystem punchParticles;

    [Header("Combat")]
    public GameObject punchHitbox;
    public float punchSpeedReduction = 4f;
    public GameObject uppercutHitbox;
    public float uppercutSpeedReduction = 2f;
    [Tooltip("Low Kick hitbox (child tagged \"Hits\" with Hitbox). Empty = the child named \"Kick\".")]
    public GameObject kickHitbox;
    public float kickSpeedReduction = 3f;

    [Header("Duck")]
    [Tooltip("While ducking the body collider is this part of its height, its bottom staying at the feet")]
    [Range(0.2f, 1f)] public float duckHeight = 0.43f;

    // State variables
    protected bool isFacingRight = false;
    protected bool isOnGround = false;
    protected bool superJumping = false;
    protected bool isSuperRunning = false;
    protected bool isPunching = false;
    protected bool isUppercutting = false;
    protected bool isKicking = false;
    protected bool isDashing = false;
    protected bool isDucking = false;
    protected bool canSuperJump = false;
    protected bool isChargingSuperJump = false;
    protected bool isStunned = false;

    // Platform tracking - NEW APPROACH
    protected Rigidbody2D currentPlatformRb;
    protected Vector2 platformVelocity;

    // Timers
    protected float duckTime = 0f;
    protected float superJumpChargeTime = 0.66f;
    protected float superJumpHeight = 15f;
    protected float stunTime = 2f;
    protected float dashTime = 0.2f;
    protected float dashCooldown = 0.5f;
    protected float lastDashTime = -1f;
    protected float lastInputTime = 0f;
    protected float dashSpeedMultiplier = 2f;
    [Header("Speed Limiter")]
    public bool enableSpeedLimiter = true;
    protected float baseRunSpeed; // Store original run speed

    protected KeyCode lastKey;
    protected PlayerData playerData;
    protected Vector2 defaultColliderSize;
    protected Vector2 defaultColliderOffset;
    [Header("Sound Effects")]
    public SoundEffects soundEffects;

    protected bool punchHitSomething = false;
    protected bool uppercutHitSomething = false;
    protected bool kickHitSomething = false;
    protected float groundCheckCooldown = 0f;
    protected const float GROUND_CHECK_DELAY = 0.1f;
    protected virtual void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();

        // ✅ Auto-find if not assigned
        if (superRunObject == null)
            superRunObject = transform.Find("SuperRun")?.gameObject;

        if (superRunTrail == null && superRunObject != null)
            superRunTrail = superRunObject.GetComponentInChildren<TrailRenderer>();

        if (superRunParticles == null && superRunObject != null)
            superRunParticles = superRunObject.GetComponentInChildren<ParticleSystem>();

        if (superRunTrail != null) superRunTrail.enabled = true;
        if (superRunParticles != null) superRunParticles.Stop(); // Start stopped

        punchHitbox.SetActive(false);
        uppercutHitbox.SetActive(false);
        if (kickHitbox == null)
        {
            Transform kick = FindChild(transform, "Kick");
            if (kick != null) kickHitbox = kick.gameObject;
        }
        if (kickHitbox != null) kickHitbox.SetActive(false);
        defaultColliderSize = playerCollider.size;
        defaultColliderOffset = playerCollider.offset;

        baseRunSpeed = runSpeed;

        playerData = GetComponent<PlayerData>();
        if (playerData != null)
            playerData.UpdateStaminaUI();
    }
    /// <summary>Applies the stats from the character's CharacterDefinition. Called when the player spawns.</summary>
    public virtual void ApplyStats(CharacterStats stats)
    {
        if (stats == null) return;

        runSpeed = stats.runSpeed;
        baseRunSpeed = stats.runSpeed;
        superRunSpeed = stats.superRunSpeed;
        jumpHeight = stats.jumpHeight;
        superJumpHeight = stats.superJumpHeight;
        dashSpeedMultiplier = stats.dashSpeedMultiplier;
        punchSpeedReduction = stats.punchSpeedReduction;
        uppercutSpeedReduction = stats.uppercutSpeedReduction;
        kickSpeedReduction = stats.kickSpeedReduction;
    }

    private static Transform FindChild(Transform root, string name)
    {
        foreach (Transform child in root)
        {
            if (child.name == name) return child;
            Transform found = FindChild(child, name);
            if (found != null) return found;
        }
        return null;
    }

    protected virtual void Update()
    {
        if (isStunned) return;

        bool wasDucking = isDucking;
        HandleDuckAndSuperJump();

        // Stop here if ducking - don't process other inputs.
        // Also on the frame the duck ends: the C that just super-jumped mustn't also kick.
        if (isDucking || wasDucking) return;

        float horizontalInput = ReadHorizontalInput();
        FlipSprite(horizontalInput);

        HandleSuperRun();
        HandleJump(horizontalInput);
        HandleAttacks();
        HandleAirDash(horizontalInput);
    }

    // ===== MOVES (override or skip these in a character's own Movement subclass) =====

    // Keyboard and touch both come through GameInput (D-Pad / A, D, arrows)
    protected float ReadHorizontalInput() => GameInput.Horizontal;

    protected virtual void HandleDuckAndSuperJump()
    {
        bool holdingDown = GameInput.Held(GameControl.Down);

        // Duck & Charge SuperJump
        if (holdingDown && isOnGround && !isDucking)
        {
            StartDucking();
        }
        else if (!holdingDown && isDucking)
        {
            StopDucking();
        }

        if (!HasSuperJump) return; // Just ducking

        // Charge SuperJump while ducking
        if (isDucking && isOnGround)
        {
            duckTime += Time.deltaTime;

            if (duckTime >= superJumpChargeTime && !isChargingSuperJump)
            {
                // Charge complete!
                soundEffects?.PlaySuperJumpCharge();

                if (punchParticles != null)
                {
                    punchParticles.transform.position = new Vector3(transform.position.x, transform.position.y, 0);
                    punchParticles.Play();
                }

                isChargingSuperJump = true;
                canSuperJump = true;
                animator.SetBool("CanSuperJump", true);

                Debug.Log("Super Jump charged!");
            }
        }

        // Perform SuperJump
        // Keyboard: C (Low Kick when standing, Super Jump when ducking). Touch: swipe up while ducking with the D-Pad
        bool superJumpPressed = Input.GetKeyDown(KeyCode.C) || GameInput.Pressed(GameControl.SwipeUp);
        if (superJumpPressed && canSuperJump && isOnGround && isDucking)
        {
            if (playerData != null && playerData.currentStamina >= 30f)
            {
                playerData.currentStamina = Mathf.Max(0, playerData.currentStamina - 30f);
                playerData.UpdateStaminaUI();
            }

            soundEffects?.PlaySuperJump();
            PerformSuperJump();
        }
    }

    protected virtual void HandleSuperRun()
    {
        // Keyboard: hold Shift. Touch: hold a finger on the screen
        isSuperRunning = (Input.GetKey(KeyCode.LeftShift) || GameInput.Held(GameControl.Hold)) && isOnGround;
        animator.SetBool("IsSuperRunning", isSuperRunning);

        // ✅ Control both trail and particles
        if (superRunTrail != null)
            superRunTrail.emitting = isSuperRunning;

        if (superRunParticles != null)
        {
            if (isSuperRunning && !superRunParticles.isPlaying)
                superRunParticles.Play();
            else if (!isSuperRunning && superRunParticles.isPlaying)
                superRunParticles.Stop();
        }
    }

    protected virtual void HandleJump(float horizontalInput)
    {
        if (GameInput.Pressed(GameControl.Up) && isOnGround) // Space / W / Up, or D-Pad Up
        {
            float jumpSpeed = isSuperRunning ? superRunSpeed : runSpeed;
            rb.velocity = new Vector2(horizontalInput * jumpSpeed, jumpHeight);
            isOnGround = false;
            superJumping = isSuperRunning;
            animator.SetBool("IsJumping", true);
        }
    }

    /// <summary>Ducking charges a Super Jump (Placeholder Man). False = ducking only (Zapaulo).</summary>
    protected virtual bool HasSuperJump => true;

    protected virtual bool CanAttack => !isPunching && !isUppercutting && !isKicking;
    protected bool IsAttacking => isPunching || isUppercutting || isKicking;

    protected virtual void HandleAttacks()
    {
        // Punching (Z / Punch button)
        if (GameInput.Pressed(GameControl.Punch) && CanAttack)
        {
            isPunching = true;
            punchHitSomething = false;
            animator.SetTrigger("TriggerPunch");
            runSpeed -= punchSpeedReduction;
            soundEffects?.PlayWhoosh();
        }

        // Uppercutting (X / Uppercut button)
        if (GameInput.Pressed(GameControl.Uppercut) && CanAttack)
        {
            isUppercutting = true;
            uppercutHitSomething = false;
            animator.SetTrigger("TriggerUppercut");
            runSpeed -= uppercutSpeedReduction;
            soundEffects?.PlayWhoosh();
        }

        // Low Kick (C / Low Kick button). Not while ducking: there C is Super Jump (Update stops before attacks)
        if (GameInput.Pressed(GameControl.LowKick) && CanAttack)
            LowKick();
    }

    /// <summary>Low Kick, like Punch: the Kick animation's events turn the hitbox on and off and end it.</summary>
    protected virtual void LowKick()
    {
        if (kickHitbox == null) return;

        isKicking = true;
        kickHitSomething = false;
        animator.SetTrigger("TriggerKick");
        runSpeed -= kickSpeedReduction;
        soundEffects?.PlayWhoosh();
    }

    protected virtual void HandleAirDash(float horizontalInput)
    {
        // Touch: swipe left / right in the air dashes at once
        if (!isOnGround && (GameInput.Pressed(GameControl.SwipeLeft) || GameInput.Pressed(GameControl.SwipeRight)))
        {
            float direction = GameInput.Pressed(GameControl.SwipeLeft) ? -1f : 1f;
            if (playerData.currentStamina >= 5 && Time.time - lastDashTime > dashCooldown)
            {
                playerData.currentStamina = Mathf.Max(0, playerData.currentStamina - 5f);
                playerData.UpdateStaminaUI();
                StartCoroutine(SideDash(direction));
            }
            return;
        }

        // Keyboard: double-tap left / right in the air (not the D-Pad: sliding the thumb would dash by accident)
        bool leftPressed = Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
        bool rightPressed = Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);
        if (!isOnGround && (leftPressed || rightPressed))
        {
            float currentTime = Time.time;
            KeyCode currentKey = leftPressed ? KeyCode.A : KeyCode.D;

            if (lastKey == currentKey && currentTime - lastInputTime < 0.25f && playerData.currentStamina >= 5)
            {
                playerData.currentStamina = Mathf.Max(0, playerData.currentStamina - 5f);
                playerData.UpdateStaminaUI();
                StartCoroutine(SideDash(horizontalInput));
            }

            lastKey = currentKey;
            lastInputTime = currentTime;
        }
    }

    protected virtual void FixedUpdate()
    {
        if (isStunned) return;

        // Decrease ground check cooldown
        if (groundCheckCooldown > 0f)
        {
            groundCheckCooldown -= Time.fixedDeltaTime;
        }

        // ✅ Get platform velocity BEFORE calculating movement
        UpdatePlatformVelocity();

        float currentRunSpeed = runSpeed;
        isOnGround = Mathf.Abs(rb.velocity.y) < 0.01f;
        SyncLanding();
        SyncEnemyFooting();

        if (isPunching || isUppercutting)
            currentRunSpeed -= punchSpeedReduction;
        else if (isKicking)
            currentRunSpeed -= kickSpeedReduction;
        else
            currentRunSpeed = isSuperRunning || superJumping ? superRunSpeed : runSpeed;

        if (isDashing)
            currentRunSpeed *= dashSpeedMultiplier;

        // Stamina drain for super run
        if (isSuperRunning)
        {
            playerData.currentStamina = Mathf.Max(0, playerData.currentStamina - 0.1f);
            playerData.UpdateStaminaUI();
            if (playerData.currentStamina <= 0f)
            {
                isSuperRunning = false;
                animator.SetBool("IsSuperRunning", false);
                superRunTrail.emitting = false;
            }
        }

        // ✅ Calculate movement with platform velocity
        // ✅ Calculate movement with platform velocity
        float horizontalInput = 0f;

        // Only allow movement if not ducking
        if (!isDucking)
        {
            horizontalInput = GameInput.Horizontal;
        }

        if (horizontalInput < 0)
        {
            // Player's desired velocity + platform velocity
            float desiredVelocityX = horizontalInput * currentRunSpeed;
            rb.velocity = new Vector2(desiredVelocityX, rb.velocity.y);
            animator.SetFloat("XSpeed", Mathf.Abs(horizontalInput * currentRunSpeed));
        }
        else if (horizontalInput > 0)
        {
            // Player's desired velocity + platform velocity
            float desiredVelocityX = horizontalInput * currentRunSpeed + platformVelocity.x;
            rb.velocity = new Vector2(desiredVelocityX, rb.velocity.y);
            animator.SetFloat("XSpeed", Mathf.Abs(horizontalInput * currentRunSpeed));
        }
        else
        {
            // Standing still - just inherit platform velocity
            rb.velocity = new Vector2(platformVelocity.x, rb.velocity.y);
            animator.SetFloat("XSpeed", 0f);
        }

        animator.SetFloat("YHeight", rb.velocity.y);
    }

    protected void UpdatePlatformVelocity()
    {
        if (currentPlatformRb != null)
        {
            platformVelocity = currentPlatformRb.velocity;
        }
        else
        {
            platformVelocity = Vector2.zero;
        }
    }

    protected void FlipSprite(float horizontalInput)
    {
        if (isFacingRight && horizontalInput < 0f || !isFacingRight && horizontalInput > 0f)
        {
            isFacingRight = !isFacingRight;
            Vector3 ls = transform.localScale;
            ls.x *= -1f;
            transform.localScale = ls;
        }
    }

    protected void StartDucking()
    {
        isDucking = true;
        duckTime = 0f;
        isChargingSuperJump = false;
        animator.SetBool("IsDucking", true);
        // Shorter collider, bottom kept at the feet
        float height = defaultColliderSize.y * duckHeight;
        float bottom = defaultColliderOffset.y - defaultColliderSize.y * 0.5f;
        playerCollider.size = new Vector2(defaultColliderSize.x, height);
        playerCollider.offset = new Vector2(defaultColliderOffset.x, bottom + height * 0.5f);
    }

    protected void StopDucking()
    {
        isDucking = false;
        canSuperJump = false;
        isChargingSuperJump = false;
        duckTime = 0f;
        animator.SetBool("IsDucking", false);
        if (HasSuperJump) animator.SetBool("CanSuperJump", false);
        playerCollider.size = defaultColliderSize;
        playerCollider.offset = defaultColliderOffset;
    }

    protected virtual void PerformSuperJump()
    {
        rb.velocity = new Vector2(rb.velocity.x, superJumpHeight);
        animator.SetBool("IsSuperJumping", true);
        animator.SetBool("IsDucking", false);
        superJumping = true;
        canSuperJump = false;
        isChargingSuperJump = false;
        StopDucking();
    }

    protected virtual IEnumerator SideDash(float direction)
    {
        if (Time.time - lastDashTime > dashCooldown && !isOnGround)
        {
            isDashing = true;
            animator.SetBool("IsDashing", true);
            superRunTrail.emitting = true;

            float originalSpeed = runSpeed;
            runSpeed *= dashSpeedMultiplier;

            rb.velocity = new Vector2(runSpeed * direction, rb.velocity.y);
            lastDashTime = Time.time;

            yield return new WaitForSeconds(dashTime);

            isDashing = false;
            runSpeed = originalSpeed;
            animator.SetBool("IsDashing", false);
            superRunTrail.emitting = false;
        }
    }

    protected IEnumerator StunPlayer(float duration)
    {
        isStunned = true;
        animator.SetBool("IsStunned", true);
        OnStunned();

        // ✅ Force reset all combat states
        if (isPunching)
        {
            isPunching = false;
            punchHitbox.SetActive(false);
        }
        if (isUppercutting)
        {
            isUppercutting = false;
            uppercutHitbox.SetActive(false);
        }
        if (isKicking)
        {
            isKicking = false;
            if (kickHitbox != null) kickHitbox.SetActive(false);
        }

        // ✅ Reset speed to base
        runSpeed = baseRunSpeed;

        yield return new WaitForSeconds(duration);

        isStunned = false;
        animator.SetBool("IsStunned", false);
    }

    public void EndPunch()
    {
        isPunching = false;

        // ✅ Safety: Only add back if we actually subtracted
        if (runSpeed < baseRunSpeed)
        {
            runSpeed += punchSpeedReduction;
            // Clamp to base speed
            runSpeed = Mathf.Min(runSpeed, baseRunSpeed);
        }

        punchHitbox.SetActive(false);
        punchHitSomething = false;
    }

    public void ActivateHitbox()
    {
        punchHitbox.SetActive(true);
    }

    public void DeactivateHitbox()
    {
        punchHitbox.SetActive(false);
    }

    public void EndUppercut()
    {
        isUppercutting = false;

        // ✅ Safety: Only add back if we actually subtracted
        if (runSpeed < baseRunSpeed)
        {
            runSpeed += uppercutSpeedReduction;
            // Clamp to base speed
            runSpeed = Mathf.Min(runSpeed, baseRunSpeed);
        }

        uppercutHitbox.SetActive(false);
        uppercutHitSomething = false;
    }

    public void EndKick()
    {
        isKicking = false;

        // Only add back if we actually subtracted
        if (runSpeed < baseRunSpeed)
            runSpeed = Mathf.Min(runSpeed + kickSpeedReduction, baseRunSpeed);

        if (kickHitbox != null) kickHitbox.SetActive(false);
        kickHitSomething = false;
    }

    // Kick animation events
    public void ActivateKickHitbox()
    {
        if (kickHitbox != null) kickHitbox.SetActive(true);
    }

    public void DeactivateKickHitbox()
    {
        if (kickHitbox != null) kickHitbox.SetActive(false);
    }

    public virtual void OnKickHit()
    {
        if (!kickHitSomething)
        {
            kickHitSomething = true;
            soundEffects?.PlayPunch();
        }
    }
    /// <summary>Called when the player gets stunned or loses: subclasses stop their own moves here.</summary>
    protected virtual void OnStunned() { }

    /// <summary>A hitbox other than Punch/Uppercut hit a wall or enemy (e.g. a character's special move).</summary>
    public virtual void OnOtherHitboxHit(Hitbox hitbox) { }

    public virtual void OnPunchHit()
    {
        if (!punchHitSomething)
        {
            punchHitSomething = true;
            soundEffects?.PlayPunch();
        }
    }

    public virtual void OnUppercutHit()
    {
        if (!uppercutHitSomething)
        {
            uppercutHitSomething = true;
            soundEffects?.PlayPunch();
        }
    }
    public void ActivateUppercutHitbox()
    {
        uppercutHitbox.SetActive(true);
    }

    public void DeactivateUppercutHitbox()
    {
        uppercutHitbox.SetActive(false);
    }

    protected virtual void OnCollisionEnter2D(Collision2D col)
    {
        if (col.gameObject.CompareTag("Platform"))
        {
            // Just track the platform's Rigidbody2D
            currentPlatformRb = col.gameObject.GetComponent<Rigidbody2D>();
        }
        if (col.gameObject.CompareTag("Ground"))
        {
            soundEffects?.PlayGroundHit();
            rb.velocity = new Vector2(rb.velocity.x, superJumpHeight * 1.5f);

            // NEW: Check stamina before launching
            if (playerData != null && !isStunned)
            {
                if (playerData.currentStamina < 40f)
                {
                    // Game Over - not enough stamina
                    TriggerGameOver();
                    return; // Don't launch player
                }
                else
                {
                    // Deduct stamina
                    playerData.currentStamina -= 40f;
                    playerData.UpdateStaminaUI();

                    // Launch player up and stun
                    StartCoroutine(StunPlayer(stunTime));

                    if (isPunching)
                    {
                        EndPunch();
                    }
                    if (isUppercutting)
                    {
                        EndUppercut();
                    }
                    if (isKicking) EndKick();
                }
            }
        }
        if (col.gameObject.CompareTag("Enemy") && !isStunned && isOnGround && !isDashing)
        {
            // Damage and stun come from the enemy's EnemyDefinition
            EnemyBase enemy = col.gameObject.GetComponent<EnemyBase>();
            if (enemy != null && (enemy.IsDefeated || !enemy.DealsContactDamage)) return;

            float staminaDamage = enemy != null ? enemy.ContactStaminaDamage : 10f;
            float stunDuration = enemy != null ? enemy.ContactStunDuration : 1f;

            TakeHit(staminaDamage, stunDuration);
        }
    }

    /// <summary>
    /// Hurts the player: stamina loss + stun (enemy contact, lava platforms...).
    /// Returns false if the hit was ignored (already stunned or dashing).
    /// </summary>
    public virtual bool TakeHit(float staminaDamage, float stunDuration)
    {
        if (isStunned || isDashing || !enabled) return false;

        superJumping = false;
        soundEffects?.PlayDamageTaken();

        if (playerData != null)
        {
            playerData.currentStamina = Mathf.Max(0, playerData.currentStamina - staminaDamage);
            playerData.UpdateStaminaUI();

            // Check if stamina reached zero (optional warning, but no game over)
            if (playerData.currentStamina <= 0)
            {
                Debug.Log("Warning: Stamina depleted!");
                // Player can continue, just can't use stamina abilities
            }
        }

        StartCoroutine(StunPlayer(stunDuration));

        if (isPunching)
        {
            EndPunch();
        }
        if (isUppercutting)
        {
            EndUppercut();
        }
        if (isKicking) EndKick();
        return true;
    }

    /// <summary>
    /// Hit from a boss attack: like TakeHit, but with no stamina left it's game over.
    /// Returns false if the hit was ignored (already stunned or dashing).
    /// </summary>
    public virtual bool TakeBossHit(float staminaDamage, float stunDuration)
    {
        if (isStunned || isDashing || !enabled) return false;

        if (playerData != null && playerData.currentStamina <= 0f)
        {
            TriggerGameOver();
            return true;
        }

        return TakeHit(staminaDamage, stunDuration);
    }

    protected virtual void OnCollisionExit2D(Collision2D col)
    {
        if (col.gameObject.CompareTag("Platform"))
        {
            if (currentPlatformRb == col.gameObject.GetComponent<Rigidbody2D>())
            {
                currentPlatformRb = null;
            }
        }
    }

    // Landing is normally caught by OnTriggerEnter2D, but that misses landings that start inside a platform's
    // trigger (e.g. jumping up through a one-way platform, or entering it during the cooldown). So every physics step:
    // standing on top of a platform and not moving up = landed, and the jump / fall animation is cleared.
    protected void SyncLanding()
    {
        if (rb.velocity.y > 0.1f || groundCheckCooldown > 0f || !IsStandingOnPlatform()) return;

        isOnGround = true;
        if (animator.GetBool("IsJumping") || animator.GetBool("IsSuperJumping") || superJumping)
        {
            superJumping = false;
            animator.SetBool("IsJumping", false);
            animator.SetBool("IsSuperJumping", false);
        }
    }

    // Standing on an enemy (Ball Devil's head, any future enemy or boss body) counts as ground, so you can jump off it.
    // The enemy may be moving up and down, so the check uses the speed relative to it instead of "not moving".
    protected void SyncEnemyFooting()
    {
        if (isOnGround || groundCheckCooldown > 0f || !IsStandingOnEnemy()) return;

        isOnGround = true;
        if (animator.GetBool("IsJumping") || animator.GetBool("IsSuperJumping") || superJumping)
        {
            superJumping = false;
            animator.SetBool("IsJumping", false);
            animator.SetBool("IsSuperJumping", false);
        }
    }

    /// <summary>A living enemy's solid body right under the feet, and not moving away from it upward.</summary>
    protected bool IsStandingOnEnemy()
    {
        if (playerCollider == null) return false;
        Bounds feet = playerCollider.bounds;
        Vector2 center = new Vector2(feet.center.x, feet.min.y - 0.05f);
        Vector2 size = new Vector2(feet.size.x * 0.9f, 0.12f);

        foreach (Collider2D col in Physics2D.OverlapBoxAll(center, size, 0f))
        {
            if (col == null || col.isTrigger) continue;
            EnemyBase enemy = col.GetComponentInParent<EnemyBase>();
            if (enemy == null || enemy.IsDefeated) continue;
            if (col.bounds.max.y > feet.min.y + 0.15f) continue; // Beside it, not on top

            float enemySpeedY = col.attachedRigidbody != null ? col.attachedRigidbody.velocity.y : 0f;
            if (rb.velocity.y - enemySpeedY <= 0.1f) return true;
        }
        return false;
    }

    /// <summary>A solid platform right under the feet (its top at the feet, not above them).</summary>
    protected bool IsStandingOnPlatform()
    {
        if (playerCollider == null) return false;
        Bounds feet = playerCollider.bounds;
        Vector2 center = new Vector2(feet.center.x, feet.min.y - 0.05f);
        Vector2 size = new Vector2(feet.size.x * 0.9f, 0.12f);

        foreach (Collider2D col in Physics2D.OverlapBoxAll(center, size, 0f))
        {
            if (col == null || col.isTrigger || !col.CompareTag("Platform")) continue;
            if (col.bounds.max.y <= feet.min.y + 0.15f) return true;
        }
        return false;
    }

    protected virtual void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Platform"))
        {
            // Only count as landing if falling down (negative Y velocity) and cooldown expired
            bool wasInAir = !isOnGround;
            bool isFallingDown = rb.velocity.y < -0.5f; // Must be falling with some speed
            bool canLand = groundCheckCooldown <= 0f;

            if (isFallingDown && canLand)
            {
                isOnGround = true;
                superJumping = false;
                animator.SetBool("IsJumping", false);
                animator.SetBool("IsSuperJumping", false);  // ADD THIS LINE
                groundCheckCooldown = GROUND_CHECK_DELAY; // Set cooldown
                // ✅ Play landing particles
                if (wasInAir && landingParticles != null)
                {
                    landingParticles.transform.position = new Vector3(
                        transform.position.x,
                        collision.bounds.max.y, // Top of platform
                        transform.position.z
                    );
                    landingParticles.Play();
                }

                Platform platform = collision.GetComponent<Platform>();
                if (platform != null && wasInAir)
                {
                    platform.OnPlayerLanded(transform.position);
                }
            }
        }
        else if (collision.CompareTag("Wall"))
        {
            // Wall contact should always cancel jump animation
            isOnGround = true;
            superJumping = false;

            animator.SetBool("IsJumping", false);
            animator.SetBool("IsSuperJumping", false);
        }
        
        if (collision.CompareTag("Ground"))
        {
            soundEffects?.PlayGroundHit();

            // NEW: Check stamina before launching
            if (playerData != null)
            {
                if (playerData.currentStamina < 40f)
                {
                    // Game Over - not enough stamina
                    TriggerGameOver();
                    return; // Don't launch player
                }
                else
                {
                    // Deduct stamina
                    playerData.currentStamina -= 40f;
                    playerData.UpdateStaminaUI();

                    // Launch player up and stun
                    rb.velocity = new Vector2(rb.velocity.x, superJumpHeight * 1.5f);
                    StartCoroutine(StunPlayer(stunTime));

                    if (isPunching)
                    {
                        EndPunch();
                    }
                    if (isUppercutting)
                    {
                        EndUppercut();
                    }
                    if (isKicking) EndKick();
                }
            }
        }
    }
    protected virtual void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Platform"))
        {
            // Only set not grounded if we're actually leaving the platform (moving up or sideways)
            if (rb.velocity.y > 0.1f)
            {
                isOnGround = false;
                if (superJumping)
                {
                    animator.SetBool("IsSuperJumping", true);
                }
                else
                {
                    animator.SetBool("IsJumping", true);
                }
            }
        }
    }
    /// <summary>Ends the run now (e.g. sent back for running too far ahead with too little stamina).</summary>
    public void ForceGameOver() => TriggerGameOver();

    /// <summary>Puts the player at a spot at once (sent back for running too far ahead), standing still.</summary>
    public virtual void TeleportTo(Vector3 position)
    {
        rb.velocity = Vector2.zero;
        rb.position = position;
        transform.position = position;
        superJumping = false;
        isOnGround = false;
        currentPlatformRb = null;
        animator.SetBool("IsSuperJumping", false);
    }

    protected void TriggerGameOver()
    {
        Debug.Log("Game Over - Insufficient stamina!");

        // Stop player movement
        rb.velocity = Vector2.zero;
        rb.isKinematic = true;

        // Disable controls
        isStunned = true;
        OnStunned();

        // Play damage sound
        soundEffects?.PlayDamageTaken();

        // Trigger Game Over Manager
        if (GameOverManager.Instance != null)
        {
            GameOverManager.Instance.TriggerGameOver();
        }

        // Disable this script to prevent further input
        this.enabled = false;
    }
}