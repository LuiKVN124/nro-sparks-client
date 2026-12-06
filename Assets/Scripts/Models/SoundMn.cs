using Assets.Scripts.Commons;
using Assets.Scripts.Sounds;
using System.Collections.Concurrent;
using UnityEngine;

namespace Assets.Scripts.Models
{
    public class SoundMn
    {
        public static int PICK_ITEM = 0;
        public static int MOVE = 1;
        public static int MEDIUM_PUNCH = 2;
        public static int MEDIUM_KICK = 3;
        public static int FLY = 4;
        public static int PANEL_OPEN = 5;
        public static int LOW_PUNCH = 6;
        public static int LOW_KICK = 7;
        public static int PANEL_CLICK = 8;
        public static int EAT_PEAN = 9;
        public static int NAMEK_KAME = 10;
        public static int XAYDA_KAME = 11;
        public static int EXPLODE_1 = 12;
        public static int TRAIDAT_KAME = 13;
        public static int HP_UP = 14;
        public static int THAIDUONGHASAN = 15;
        public static int HOISINH = 16;
        public static int BIG_EXPLODE = 17;
        public static int NAMEK_LAZER = 18;
        public static int FIREWORK = 19;
        public static int AIR_SHIP = 20;
        public static int TAITAONANGLUONG = 21;
        public static int GONG = 22;
        public static int BUTTON_CLOSE = 23;
        public static int BUTTON_CLICK = 24;
        public static int OPEN_DIALOG = 25;
        public static int MONSTER_KAME = 26;

        public static AudioClip SoundBGLoop;
        public static AudioClip[] music;
        public static bool isSound = true;
        public static bool isNotPlay;

        private struct SfxCommand
        {
            public int id;
            public float volume;
        }

        private static GameObject audioRoot;
        private static AudioSource bgmSource;
        private static AudioSource sfxSource;
        private static readonly ConcurrentQueue<SfxCommand> pendingSfx = new ConcurrentQueue<SfxCommand>();
        private static volatile bool pendingPlayBgr;
        private static volatile bool pendingStopAll;
        private static float lastMoveSfxTime;

        public static void Load()
        {
            if (audioRoot == null)
            {
                audioRoot = new GameObject("NRO_AudioManager");
                Object.DontDestroyOnLoad(audioRoot);
                bgmSource = audioRoot.AddComponent<AudioSource>();
                bgmSource.playOnAwake = false;
                bgmSource.loop = true;
                bgmSource.volume = 0.35f;

                sfxSource = audioRoot.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
                sfxSource.volume = 1f;
            }

            SoundBGLoop = Resources.Load<AudioClip>("Sounds/train");
            music = new AudioClip[27];
            for (int i = 0; i < music.Length; i++)
            {
                music[i] = Resources.Load<AudioClip>("Sounds/" + i);
            }
        }

        public static void Update()
        {
            if (sfxSource == null || music == null)
            {
                return;
            }
            if (pendingStopAll)
            {
                pendingStopAll = false;
                if (bgmSource != null) bgmSource.Stop();
                if (sfxSource != null) sfxSource.Stop();
                while (pendingSfx.TryDequeue(out _)) { }
            }
            if (pendingPlayBgr)
            {
                pendingPlayBgr = false;
                if (SoundManager.instance.isPlay && bgmSource != null && SoundBGLoop != null)
                {
                    if (!bgmSource.isPlaying || bgmSource.clip != SoundBGLoop)
                    {
                        bgmSource.clip = SoundBGLoop;
                        bgmSource.loop = true;
                        bgmSource.volume = 0.35f;
                        bgmSource.Play();
                    }
                }
            }

            int played = 0;
            while (played < 8 && pendingSfx.TryDequeue(out SfxCommand cmd))
            {
                if (cmd.id >= 0 && cmd.id < music.Length && music[cmd.id] != null)
                {
                    sfxSource.PlayOneShot(music[cmd.id], Mathf.Clamp01(cmd.volume));
                    played++;
                }
            }
        }

        public static void PlaySkillSound(int skillTemplateId, int paintId, int gender, float volumeScale = 1f)
        {
            if (isNotPlay || !SoundManager.instance.isPlay)
            {
                return;
            }
            float v = Mathf.Clamp(volumeScale, 0.2f, 1f);
            switch (skillTemplateId)
            {
                // Danh thuong (Dam / Da 3 hanh tinh & De tu)
                case 0:
                case 1:
                case 2:
                case 18:
                case 19:
                case 20:
                {
                    bool isKick = Utils.random(0, 2) == 0;
                    int num = Utils.random(0, 3);
                    int clipId = isKick
                        ? ((num != 0) ? MEDIUM_KICK : LOW_KICK)
                        : ((num != 0) ? MEDIUM_PUNCH : LOW_PUNCH);
                    playSound(clipId, 0.95f * v);
                    return;
                }
                // Kamejoko / Super Kamejoko
                case 6:
                case 24:
                case 33:
                    playSound(TRAIDAT_KAME, 0.95f * v);
                    return;
                // Masendan / Masenko
                case 7:
                case 25:
                    playSound(NAMEK_KAME, 0.9f * v);
                    return;
                // Sokidan / Final Flash / Bigbang Flash
                case 8:
                case 26:
                case 35:
                    playSound(XAYDA_KAME, 0.9f * v);
                    return;
                // Thai duong ha san
                case 9:
                    playSound(THAIDUONGHASAN, 1f * v);
                    return;
                // Tri thuong
                case 10:
                    playSound(HOISINH, 0.85f * v);
                    return;
                // Tai tao nang luong
                case 11:
                    playSound(TAITAONANGLUONG, 0.9f * v);
                    return;
                // Qua cau Genki
                case 12:
                    playSound(GONG, 1f * v);
                    return;
                // Tia huy diet / Lazer
                case 13:
                    playSound(NAMEK_LAZER, 0.95f * v);
                    return;
                // Tu phat no
                case 14:
                    playSound(BIG_EXPLODE, 1f * v);
                    return;
                // Kaioken / Hoa khong lo / Hoa khi / Khien / Suc manh tuyet doi
                case 15:
                case 16:
                case 17:
                case 32:
                case 36:
                    playSound(GONG, 0.9f * v);
                    return;
                // Thoi mien / Dich chuyen / Ma phong ba
                case 30:
                case 31:
                case 34:
                    playSound(EXPLODE_1, 0.9f * v);
                    return;
                default:
                    // Fallback theo paintId / hanh tinh cho nguoi choi khac hoac chieu chua map
                    if (paintId >= 0 && paintId <= 6)
                    {
                        bool isKick = Utils.random(0, 2) == 0;
                        playSound(isKick ? MEDIUM_KICK : MEDIUM_PUNCH, 0.85f * v);
                    }
                    else if (gender == 0)
                    {
                        playSound(TRAIDAT_KAME, 0.85f * v);
                    }
                    else if (gender == 1)
                    {
                        playSound(NAMEK_KAME, 0.85f * v);
                    }
                    else
                    {
                        playSound(XAYDA_KAME, 0.85f * v);
                    }
                    return;
            }
        }

        public static void playerFly()
        {
            if (Time.realtimeSinceStartup - lastMoveSfxTime > 0.35f)
            {
                lastMoveSfxTime = Time.realtimeSinceStartup;
                playSound(FLY, 0.45f);
            }
        }

        public static void playerRun(float volumn)
        {
            playSound(MOVE, volumn / 2f);
        }

        public static void playerFall()
        {
            playSound(MOVE, 0.3f);
        }

        public static void playerJump()
        {
            playSound(MOVE, 0.25f);
        }

        public static void playerPunch(bool isKick)
        {
            int num = Utils.random(0, 3);
            if (isKick)
            {
                playSound((num != 0) ? MEDIUM_KICK : LOW_KICK, 0.95f);
            }
            else
            {
                playSound((num != 0) ? MEDIUM_PUNCH : LOW_PUNCH, 0.95f);
            }
        }

        public static void panelOpen() { playSound(PANEL_OPEN, 0.5f); }
        public static void ButtonClose() { playSound(BUTTON_CLOSE, 0.5f); }
        public static void buttonClick() { playSound(BUTTON_CLICK, 0.5f); }
        public static void OpenMenu() { playSound(BUTTON_CLOSE, 0.5f); }
        public static void panelClick() { playSound(PANEL_CLICK, 0.5f); }
        public static void eatPeans() { playSound(EAT_PEAN, 0.6f); }
        public static void OpenDialog() { playSound(OPEN_DIALOG, 0.5f); }
        public static void thaiduonghasan() { playSound(THAIDUONGHASAN, 1f); }
        public static void taitao(float volume) { playSound(TAITAONANGLUONG, volume); }
        public static void taitao2(float volume) { playSound(FIREWORK, volume); }
        public static void traidatKame() { playSound(TRAIDAT_KAME, 0.95f); }
        public static void namekKame() { playSound(NAMEK_KAME, 0.85f); }
        public static void nameLazer() { playSound(NAMEK_LAZER, 0.9f); }
        public static void xaydaKame() { playSound(XAYDA_KAME, 0.85f); }
        public static void explodeKame() { playSound(EXPLODE_1, 0.65f); }
        public static void hoisinh() { playSound(HOISINH, 0.7f); }
        public static void explode() { playSound(BIG_EXPLODE, 0.85f); }
        public static void startExplode() { playSound(GONG, 0.9f); }
        public static void airShip() { playSound(AIR_SHIP, 0.85f); }
        public static void pickItem() { playSound(PICK_ITEM, 0.45f); }

        public static void playSoundBgr()
        {
            if (SoundManager.instance.isPlay)
            {
                pendingPlayBgr = true;
            }
        }

        public static void stopSoundBgr()
        {
            if (bgmSource != null)
            {
                bgmSource.Stop();
            }
        }

        public static void stopAll()
        {
            pendingStopAll = true;
        }

        public static void playSound(int id, float volume)
        {
            play(id, volume);
        }

        public static void play(int id, float volume)
        {
            if (!isNotPlay && SoundManager.instance.isPlay)
            {
                pendingSfx.Enqueue(new SfxCommand { id = id, volume = volume });
            }
        }
    }
}
