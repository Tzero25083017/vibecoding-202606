using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class PauseManager : MonoBehaviour
{
    // ポーズ画面
    // Pause screen
    public GameObject pauseUI;

    // ゲーム本体
    // Main game
    public GameObject gameRoot;

    // 音楽・ビート管理
    // Music and beat manager
    public MusicBeatManager musicBeatManager;

    // オープニング・メニュー管理
    // Opening and menu manager
    public OpeningManager openingManager;

    // ポーズ中かどうか
    // Whether the game is paused
    private bool isPaused = false;

    public WordJudge wordJudge;


    // ポーズメニューのカーソル
    // Pause menu pointers
    public GameObject resumePointer;
    public GameObject retryPointer;
    public GameObject mainMenuPointer;

    void Start()
    {
        // 最初はポーズ画面を非表示
        // Hide pause UI at startup
        if (pauseUI != null)
        {
            pauseUI.SetActive(false);
        }

        Time.timeScale = 1f;
    }

    void Update()
    {
        // ゲーム本体が表示されていない時はESCを無効にする
        // Disable ESC when the main game is not active
        if (gameRoot == null || !gameRoot.activeInHierarchy)
        {
            return;
        }

        // ESCキーでポーズ切り替え
        // Toggle pause with ESC key
        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (isPaused)
            {
                ResumeGame();
            }
            else
            {
                PauseGame();
            }
        }
    }

    public void PauseGame()
    {
        if (isPaused)
        {
            return;
        }

        isPaused = true;

        // ゲーム時間を停止
        // Stop game time
        Time.timeScale = 0f;
        if (wordJudge != null && wordJudge.playerAttack != null)
            wordJudge.playerAttack.SetAudioPaused(true);


        if (resumePointer != null)
        {
            resumePointer.SetActive(false);
        }

        if (retryPointer != null)
        {
            retryPointer.SetActive(false);
        }

        if (mainMenuPointer != null)
        {
            mainMenuPointer.SetActive(false);
        }


        // ポーズ画面を表示
        // Show pause UI
        if (pauseUI != null)
        {
            pauseUI.SetActive(true);
        }

        // 音楽とビートを停止
        // Pause music and beat processing
        if (musicBeatManager != null)
        {
            musicBeatManager.PauseMusicGame();
        }
    }

    public void ResumeGame()
    {
        if (!isPaused)
        {
            return;
        }

        isPaused = false;

        // ゲーム時間を再開
        // Resume game time
        Time.timeScale = 1f;
        if (wordJudge != null && wordJudge.playerAttack != null)
            wordJudge.playerAttack.SetAudioPaused(false);

        // ポーズ画面を非表示
        // Hide pause UI
        if (pauseUI != null)
        {
            pauseUI.SetActive(false);
        }

        // 音楽とビートを再開
        // Resume music and beat processing
        if (musicBeatManager != null)
        {
            musicBeatManager.ResumeMusicGame();
        }

        // 次のフレームで入力欄にフォーカスを戻す
        // Restore input focus on the next frame
        StartCoroutine(FocusInputNextFrame());
    }

    // 1フレーム待ってから入力欄にフォーカスする
    // Focus the input field after waiting one frame
    private IEnumerator FocusInputNextFrame()
    {
        yield return null;

        if (wordJudge != null)
        {
            wordJudge.FocusAnswerInput();
        }
    }

    public void RetryGame()
    {
        // ポーズ状態を解除
        // Clear pause state
        isPaused = false;
        Time.timeScale = 1f;

        if (pauseUI != null)
        {
            pauseUI.SetActive(false);
        }

        if (openingManager != null)
        {
            openingManager.RetryGame();
        }
    }

    public void BackToMainMenu()
    {
        // ポーズ状態を解除
        // Clear pause state
        isPaused = false;
        Time.timeScale = 1f;

        if (pauseUI != null)
        {
            pauseUI.SetActive(false);
        }

        if (openingManager != null)
        {
            openingManager.BackToMenu();
        }
    }
}