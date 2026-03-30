using Unity.Netcode;
using UnityEngine;

public class AnimationControllerMalteSimple : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Animator _animator;

    private FPSPlayerController _playerController;
    private WeaponController _weaponController;

    // Base Layer animations
    private const string IDLE = "PlayerRob_Idle";
    private const string IDLE_CROUCH = "PlayerRob_Idle_Crouching";
    private const string WALK_F = "PlayerRob_Walk_F";
    private const string WALK_F_CROUCH = "PlayerRob_Walk_F_Crouching";
    private const string WALK_B = "PlayerRob_Walk_B";
    private const string WALK_B_CROUCH = "PlayerRob_Walk_B_Crouching";
    private const string STRAFE_L = "PlayerRob_Straif_L";
    private const string STRAFE_L_CROUCH = "PlayerRob_Straif_L_Crouching";
    private const string STRAFE_R = "PlayerRob_Straif_R";
    private const string STRAFE_R_CROUCH = "PlayerRob_Straif_R_Crouching";
    private const string JUMP = "PlayerRob_Jump";
    private const string IN_AIR = "PlayerRob_InAir";
    private const string LANDING = "PlayerRob_Landing";

    // UpperBody Layer animations
    private const string HOLDING = "PlayerRob_Hip_Ak5c";
    private const string ADS = "PlayerRob_ADS_Ak5c";
    private const string SHOOT = "PlayerRob_Hip_Shoot_Ak5c";
    private const string ADS_SHOOT = "PlayerRob_ADS_Shoot_Ak5c";
    private const string RELOAD = "PlayerRob_Reloading_Ak5c";
    private const string EMOTE_WAVE = "PlayerRob_Emote_Wave_Ak5c";
    private const string EMOTE_FORWARD = "PlayerRob_Emote_Forward_Ak5c";

    // Layer indices
    private const int BASE_LAYER = 0;
    private const int UPPERBODY_LAYER = 1;

    [Header("Animation Settings")]
    [SerializeField] private float _shootAnimationBlendTime = 0.1f;
    [SerializeField] private float _adsBlendTime = 0.2f;

    [Header("Debug")]
    [SerializeField] private bool _showDebugLogs = true;

    [Header("Input Settings")]
    [SerializeField] private float _inputDeadzone = 0.1f;

    private string _currentState;
    private string _currentAnimation;
    private string _currentUpperBodyAnimation;
    private bool _isADS = false;
    private bool _wasGrounded = true;
    private float _lastGroundedTime = 0f;
    private const float GROUNDED_BUFFER = 0.1f;

    private void Awake()
    {
        _playerController = GetComponent<FPSPlayerController>();
        _weaponController = GetComponent<WeaponController>();

        if (_animator == null)
        {
            _animator = GetComponentInChildren<Animator>();
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsOwner)
        {
            if (_playerController != null)
            {
                _playerController.OnStateChanged += HandleStateChange;
            }

            if (_weaponController != null)
            {
                _weaponController.OnADSChanged += HandleADSChange;
            }

            // Start with holding animation
            _animator.Play(HOLDING, UPPERBODY_LAYER);
            _currentUpperBodyAnimation = HOLDING;
        }
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (IsOwner)
        {
            if (_playerController != null)
            {
                _playerController.OnStateChanged -= HandleStateChange;
            }

            if (_weaponController != null)
            {
                _weaponController.OnADSChanged -= HandleADSChange;
            }
        }
    }

    private void Update()
    {
        if (!IsOwner || _animator == null || _playerController == null) return;

        HandleJumpAnimations();
        UpdateLocomotionAnimation();
    }

    private void HandleJumpAnimations()
    {
        CharacterController controller = _playerController.GetComponent<CharacterController>();
        bool isGrounded = controller.isGrounded;

        // Update grounded time
        if (isGrounded)
        {
            _lastGroundedTime = Time.time;
        }

        // Use buffer to prevent flickering
        bool isStablyGrounded = (Time.time - _lastGroundedTime) < GROUNDED_BUFFER;

        // Just jumped (was grounded, now not grounded)
        if (_wasGrounded && !isStablyGrounded && _currentAnimation != JUMP && _currentAnimation != IN_AIR)
        {
            _currentAnimation = JUMP;
            _animator.CrossFadeInFixedTime(JUMP, 0.1f, BASE_LAYER);
            StartCoroutine(TransitionToInAir());
        }
        // Just landed (was in air, now grounded)
        else if (!_wasGrounded && isStablyGrounded && (_currentAnimation == IN_AIR || _currentAnimation == JUMP))
        {
            _currentAnimation = LANDING;
            _animator.CrossFadeInFixedTime(LANDING, 0.1f, BASE_LAYER);
            StartCoroutine(TransitionFromLanding());
        }

        _wasGrounded = isStablyGrounded;
    }

    private System.Collections.IEnumerator TransitionToInAir()
    {
        AnimationClip[] clips = _animator.runtimeAnimatorController.animationClips;
        float clipLength = 0f;

        foreach (var clip in clips)
        {
            if (clip.name == JUMP)
            {
                clipLength = clip.length;
                break;
            }
        }

        yield return new WaitForSeconds(clipLength * 0.7f);

        if (!_playerController.GetComponent<CharacterController>().isGrounded)
        {
            _currentAnimation = IN_AIR;
            _animator.CrossFadeInFixedTime(IN_AIR, 0.15f, BASE_LAYER);
        }
    }

    private System.Collections.IEnumerator TransitionFromLanding()
    {
        AnimationClip[] clips = _animator.runtimeAnimatorController.animationClips;
        float clipLength = 0f;

        foreach (var clip in clips)
        {
            if (clip.name == LANDING)
            {
                clipLength = clip.length;
                break;
            }
        }

        yield return new WaitForSeconds(clipLength * 0.8f);

        // Force update to correct locomotion state
        _currentAnimation = "";
    }

    private void UpdateLocomotionAnimation()
    {
        // Skip if we're jumping, in air, or landing
        if (_currentAnimation == JUMP || _currentAnimation == IN_AIR || _currentAnimation == LANDING)
        {
            return;
        }

        Vector2 moveInput = _playerController.MoveInput;
        string newAnimation = GetAnimationForState(_currentState, moveInput);

        if (newAnimation != _currentAnimation)
        {
            if (_showDebugLogs)
            {
                Debug.Log($"[ANIMATION] State: {_currentState}, MoveInput: {moveInput}, Magnitude: {moveInput.magnitude} -> Animation: {newAnimation}");
            }

            _currentAnimation = newAnimation;
            _animator.CrossFadeInFixedTime(newAnimation, 0.15f, BASE_LAYER);
        }
    }

    private void HandleStateChange(string state)
    {
        if (state != _currentState)
        {
            _currentState = state;
        }
    }

    private void HandleADSChange(bool isAiming)
    {
        if (_animator == null) return;

        Debug.Log($"[ANIMATION] HandleADSChange called - isAiming: {isAiming}, _isADS was: {_isADS}");

        _isADS = isAiming;

        string targetAnimation = isAiming ? ADS : HOLDING;

        // Always play the animation to override any shoot animations
        _animator.CrossFadeInFixedTime(targetAnimation, _adsBlendTime, UPPERBODY_LAYER);
        _currentUpperBodyAnimation = targetAnimation;

        if (_showDebugLogs)
        {
            Debug.Log($"[ANIMATION] ADS Changed: {isAiming} -> Playing: {targetAnimation}");
        }
    }

    public void TriggerShootAnimation()
    {
        if (_animator == null) return;

        string shootAnimation = _isADS ? ADS_SHOOT : SHOOT;

        _animator.CrossFadeInFixedTime(shootAnimation, _shootAnimationBlendTime, UPPERBODY_LAYER);

        if (_showDebugLogs)
        {
            Debug.Log($"[ANIMATION] Shoot -> Playing: {shootAnimation}");
        }

        // Don't update _currentUpperBodyAnimation - let HandleADSChange override
    }


    private string GetAnimationForState(string state, Vector2 moveInput)
    {
        bool isCrouching = state == "Crouch" || state == "Crouch_walk";
        bool isMoving = moveInput.magnitude > _inputDeadzone;

        if (!isMoving)
        {
            return isCrouching ? IDLE_CROUCH : IDLE;
        }

        if (Mathf.Abs(moveInput.y) > Mathf.Abs(moveInput.x))
        {
            if (moveInput.y > 0)
            {
                return isCrouching ? WALK_F_CROUCH : WALK_F;
            }
            else
            {
                return isCrouching ? WALK_B_CROUCH : WALK_B;
            }
        }
        else
        {
            if (moveInput.x < 0)
            {
                return isCrouching ? STRAFE_L_CROUCH : STRAFE_L;
            }
            else
            {
                return isCrouching ? STRAFE_R_CROUCH : STRAFE_R;
            }
        }
    }

    public void PlayReloadAnimation()
    {
        if (_animator == null) return;

        _animator.CrossFadeInFixedTime(RELOAD, 0.2f, UPPERBODY_LAYER);
        _currentUpperBodyAnimation = RELOAD;

        if (_showDebugLogs)
        {
            Debug.Log("[ANIMATION] Playing reload animation");
        }

        StartCoroutine(ReturnToIdleAfterReload());
    }

    public void PlayEmoteAnimation(string emoteName)
    {
        if (_animator == null) return;

        string emoteAnimation = emoteName switch
        {
            "Wave" => EMOTE_WAVE,
            "Forward" => EMOTE_FORWARD,
            _ => null
        };

        if (emoteAnimation == null)
        {
            Debug.LogWarning($"[ANIMATION] Unknown emote: {emoteName}");
            return;
        }

        _animator.CrossFadeInFixedTime(emoteAnimation, 0.2f, UPPERBODY_LAYER);
        _currentUpperBodyAnimation = emoteAnimation;

        if (_showDebugLogs)
        {
            Debug.Log($"[ANIMATION] Playing emote animation: {emoteAnimation}");
        }

        StartCoroutine(ReturnToIdleAfterEmote(emoteAnimation));
    }

    private System.Collections.IEnumerator ReturnToIdleAfterEmote(string emoteAnimationName)
    {
        AnimationClip[] clips = _animator.runtimeAnimatorController.animationClips;
        float clipLength = 0f;

        foreach (var clip in clips)
        {
            if (clip.name == emoteAnimationName)
            {
                clipLength = clip.length;
                break;
            }
        }

        yield return new WaitForSeconds(clipLength * 0.95f);

        string returnAnimation = _isADS ? ADS : HOLDING;

        if (_currentUpperBodyAnimation != returnAnimation)
        {
            _animator.CrossFadeInFixedTime(returnAnimation, 0.15f, UPPERBODY_LAYER);
            _currentUpperBodyAnimation = returnAnimation;
        }
    }

    private System.Collections.IEnumerator ReturnToIdleAfterReload()
    {
        AnimationClip[] clips = _animator.runtimeAnimatorController.animationClips;
        float clipLength = 0f;

        foreach (var clip in clips)
        {
            if (clip.name == RELOAD)
            {
                clipLength = clip.length;
                break;
            }
        }

        yield return new WaitForSeconds(clipLength * 0.9f);

        string returnAnimation = _isADS ? ADS : HOLDING;

        if (_currentUpperBodyAnimation != returnAnimation)
        {
            _animator.CrossFadeInFixedTime(returnAnimation, 0.15f, UPPERBODY_LAYER);
            _currentUpperBodyAnimation = returnAnimation;
        }
    }
}