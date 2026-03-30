using System;
using System.Collections.Generic;
using UnityEngine;

public class GhostBrain : MonoBehaviour
{
    [SerializeField] private BaseAction _startAction;
    [SerializeField] private float _evaluationInterval = 1f;
    [SerializeField] private List<BaseAction> _actions;
    private float _lastEvaluationTime;
    private BaseAction _currentAction;
    private bool _actionInProgress = false;

    private void Start()
    {
        foreach (var action in GetComponents<BaseAction>())
        {
            _actions.Add(action);
            action.OnActionComplete += OnActionCompleted;
        }
    }

    private void Update()
    {
        if (Time.time - _lastEvaluationTime >= _evaluationInterval)
        {
            EvaluateActions();
            _lastEvaluationTime = Time.time;
        }
    }
    
    private void EvaluateActions()
    {
        foreach (var action in _actions)
        {
            action.UpdateDecay();
        }

        if (_actionInProgress)
        {
            return;
        }

        BaseAction bestAction = GetBestAction();

        if (bestAction != _currentAction)
        {
            ExecuteAction(bestAction);
        }
    }

    private void ExecuteAction(BaseAction bestAction)
    {
        _currentAction = bestAction;
        _actionInProgress = true;
        print("Executing " + bestAction);
        bestAction.Execute();
    }

    private BaseAction GetBestAction()
    {
        BaseAction bestAction = null;
        float currentHighestScore = float.MinValue;
        foreach (BaseAction action in _actions)
        {
            float score = action.CalculateUtilityScore();
            if (score > currentHighestScore)
            {
                currentHighestScore = score;
                bestAction = action;
            }
        }
        print("The winner is: " + bestAction + " with a score of " + currentHighestScore);
        return bestAction;
    }
    
    private void OnActionCompleted(BaseAction completedAction)
    {
        if (completedAction == _currentAction)
        {
            _actionInProgress = false;
            _currentAction = null;
        }
    }
}
