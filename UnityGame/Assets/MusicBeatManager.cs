using System.Collections;
using UnityEngine;

/// <summary>
/// Keeps the existing scene component and music controls, but no longer uses
/// BPM, beats, or song length to drive combat. WordJudge owns each round.
/// </summary>
public class MusicBeatManager : MonoBehaviour
{
    public AudioSource musicSource;
    public WordJudge wordJudge;
    public GameObject enemy;
    [Min(0f)] public float firstEnemyDelay = 0.25f;

    private Coroutine startRoutine;
    private bool isPaused;

    public void ResetMusicGame()
    {
        if (startRoutine != null) StopCoroutine(startRoutine);
        isPaused = false;
        if (musicSource != null)
        {
            musicSource.Stop();
            musicSource.time = 0f;
            musicSource.Play();
        }
        if (enemy != null) enemy.SetActive(false);
        startRoutine = StartCoroutine(BeginFirstRound());
    }

    private IEnumerator BeginFirstRound()
    {
        yield return new WaitForSeconds(firstEnemyDelay);
        startRoutine = null;
        if (wordJudge != null && wordJudge.isActiveAndEnabled && !wordJudge.IsGameOver() && !wordJudge.IsGameComplete) wordJudge.StartRound();
    }

    private void OnDisable() => StopMusicGame();

    public void PauseMusicGame()
    {
        if (isPaused) return;
        isPaused = true;
        if (musicSource != null) musicSource.Pause();
    }

    /// <summary>Ends the current run's music without resetting persistent game data.</summary>
    public void StopMusicGame()
    {
        if (startRoutine != null) StopCoroutine(startRoutine);
        startRoutine = null;
        isPaused = false;
        if (musicSource != null) musicSource.Stop();
    }

    public void ResumeMusicGame()
    {
        if (!isPaused) return;
        isPaused = false;
        if (musicSource != null) musicSource.UnPause();
    }
}
