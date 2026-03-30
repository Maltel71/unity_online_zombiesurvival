using UnityEngine;

public abstract class BaseAction : MonoBehaviour
{
    [SerializeField] protected Consideration[] _considerations;
    
    public System.Action<BaseAction> OnActionComplete;
    
    [System.Serializable]
    public class Consideration
    {
        public string ConsiderationName;
        public ConsiderationType Type;
        public BooleanCheckType BooleanType;
        [Range(0f, 100f)] public float InitialValue = 100f;
        [Range(0f, 100f)] public float CurrentValue;
        [Range(0f, 10f)] public float DecayRate;
        public AnimationCurve Curve = AnimationCurve.EaseInOut(1f, 1f, 0f, 0f);
        
        public enum BooleanCheckType 
        {
            // When adding new boolean checks:
            // 1. Add enum value here
            // 2. Add case in GetBooleanValue() switch
            // 3. Add method in GameState
            
            None,
            InstrumentsAvailable,
            AreaQuiet,
            PlayerNearby,
            LightsOn,
        }
    }
    
    private void Start()
    {
        foreach (Consideration consideration in _considerations)
        {
            consideration.CurrentValue = consideration.InitialValue;
        }
    }
    
    public float CalculateUtilityScore()
    {
        float totalScore = 1;

        foreach (Consideration consideration in _considerations)
        {
            float considerationScore = EvaluateConsideration(consideration);
            totalScore *= considerationScore;
        }
        
        return totalScore;
    }

    private float EvaluateConsideration(Consideration consideration)
    {
        switch (consideration.Type)
        {
            case ConsiderationType.Value:
                float normalizedInput = consideration.CurrentValue / 100f;
                return consideration.Curve.Evaluate(normalizedInput);
            
            // case ConsiderationType.Boolean:
            //     return GetBooleanValue(consideration) ? 1f : 0f;
            //
            // case ConsiderationType.Distance:
            //     return EvaluateDistanceConsideration(consideration);                
        }

        return 0f;
    }

    private void EvaluateDistanceConsideration(Consideration consideration)
    {
        // throw new System.NotImplementedException();
    }

    private void GetBooleanValue(Consideration consideration)
    {
        // throw new System.NotImplementedException();
    }

    public void UpdateDecay()
    {
        foreach (Consideration consideration in _considerations)
        {
            consideration.CurrentValue -= consideration.DecayRate;
        }
    }
    
    public abstract void Execute();
    
    protected void CompleteAction()
    {
        OnActionComplete?.Invoke(this);
    }

    public enum ConsiderationType
    {
        Value,
        Boolean,
        Distance
    }
}