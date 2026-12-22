using Godot;
using System.Collections.Generic;

// Background and movement cues are local. Calls, impacts and aid come from
// their source in the world, so a player can turn towards an unseen casualty.
public partial class CoastAudio : Node
{
    private readonly RandomNumberGenerator _rng = new();
    private readonly AudioStreamPlayer[] _foot = new AudioStreamPlayer[4];
    private readonly AudioStreamPlayer[] _hoof = new AudioStreamPlayer[3];
    private readonly AudioStreamPlayer[] _birds = new AudioStreamPlayer[3];
    private readonly AudioStreamPlayer3D[] _spatial = new AudioStreamPlayer3D[16];
    private readonly Dictionary<string, (AudioStreamWav clip, float db, float reach)> _cues = new();
    private int _nextSpatial;
    private AudioStreamPlayer _ambience = null!;
    private bool _forest;
    private bool? _playingForest;
    private AudioStreamPlayer _timber = null!;
    private AudioStreamPlayer _salvage = null!;
    private AudioStreamPlayer _gate = null!;
    private AudioStreamPlayer _soil = null!;
    private AudioStreamPlayer _call = null!;
    private int _lastFoot = -1, _lastHoof = -1, _lastBird = -1;
    private double _birdDelay, _soilDelay, _callDelay;
    private bool _muted;

    public bool Muted
    {
        get => _muted;
        set
        {
            if (_muted == value) return;
            _muted = value;
            if (!IsNodeReady()) return;
            _ambience.VolumeDb = value ? -80f : FadeFloor;
            if (!value) return;
            StopCues();
        }
    }

    private const float FadeFloor = -56f;
    public void SetForest(bool forest) => _forest = forest;

    // The title scene and generated woodland share one looping voice.
    // Delay the choice until the first frame so a fresh launch never starts
    // playing ocean ambience while the game is still opening the forest.
    private void UpdateAmbience(float dt)
    {
        if (_muted) return;
        if (_forest != _playingForest)
        {
            if (_playingForest.HasValue && _ambience.VolumeDb > FadeFloor)
            {
                _ambience.VolumeDb = Mathf.MoveToward(_ambience.VolumeDb, FadeFloor, 320f * dt);
                return;
            }
            _ambience.Stop();
            var clip = _forest ? "Forest/forest" : "shore";
            var stream = GD.Load<AudioStreamWav>($"res://Audio/{clip}.wav");
            stream.LoopBegin = 0;
            stream.LoopEnd = Mathf.RoundToInt((float)stream.GetLength() * stream.MixRate);
            stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            _ambience.Stream = stream;
            _ambience.Play(_rng.RandfRange(0f, (float)stream.GetLength() * .85f));
            _playingForest = _forest;
        }
        var volume = _forest ? -16.5f : -11.5f;
        if (_ambience.VolumeDb != volume)
            _ambience.VolumeDb = Mathf.MoveToward(_ambience.VolumeDb, volume, 140f * dt);
    }

    private AudioStreamPlayer Voice(string clip, float db)
    {
        var player = new AudioStreamPlayer
        {
            Name = clip,
            Stream = GD.Load<AudioStreamWav>($"res://Audio/{clip}.wav"),
            VolumeDb = db,
            MaxPolyphony = 2,
        };
        AddChild(player);
        return player;
    }

    public override void _Ready()
    {
        _rng.Randomize();
        _ambience = new AudioStreamPlayer { Name = "Ambience", VolumeDb = FadeFloor };
        AddChild(_ambience);
        for (int i = 0; i < _foot.Length; ++i)
            _foot[i] = Voice($"step{i}", -9.5f);
        for (int i = 0; i < _hoof.Length; ++i)
            _hoof[i] = Voice($"stomp{i}", -5f);
        for (int i = 0; i < _birds.Length; ++i)
            _birds[i] = Voice($"bird{i}", -23f);
        _birdDelay = _rng.RandfRange(3f, 7f);
        _timber = Voice("place", -5.5f);
        _salvage = Voice("remove", -7f);
        _gate = Voice("gate", -5f);
        _soil = Voice("level", -8f);
        _call = Voice("call", -4f);

        void Cue(string name, float db, float metres) =>
            _cues[name] = (GD.Load<AudioStreamWav>($"res://Audio/Danger/{name}.wav"), db, metres);
        Cue("warning", -1.5f, 68f);
        Cue("windup", -2f, 32f);
        Cue("snap", -4f, 26f);
        Cue("collapse", -1.5f, 56f);
        Cue("cry", -2.5f, 62f);
        Cue("rescue", -4f, 25f);
        Cue("dodge", -7f, 18f);
        Cue("hurt", -3f, 28f);
        Cue("lure", -6f, 56f);
        Cue("pipe", -2f, 23f);
        foreach(string kind in CoastKit.Materials.Keys)
            _cues[kind]=(GD.Load<AudioStreamWav>($"res://Audio/Gather/{kind}.wav"),
                kind=="timber"?-3.5f:-6f,kind=="timber"?24:13);
        for (int i = 0; i < _spatial.Length; ++i)
        {
            _spatial[i] = new AudioStreamPlayer3D
            {
                // Linear fade to MaxDistance avoids a near-field volume spike.
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled,
                PanningStrength = .86f
            };
            AddChild(_spatial[i]);
        }
    }

    public void Danger(string cue, Vector3 at)=>Spatial(cue,at);
    public void Gather(string kind, Vector3 at)=>Spatial(kind,at);

    private void Spatial(string cue, Vector3 at)
    {
        if (_muted || !IsNodeReady() || !_cues.TryGetValue(cue, out var sound)) return;
        // Independent voices avoid moving an earlier cry to a second animal.
        var source = _spatial[_nextSpatial];
        _nextSpatial = (_nextSpatial + 1) % _spatial.Length;
        source.Stop();
        source.Stream = sound.clip;
        source.VolumeDb = sound.db;
        source.MaxDistance = sound.reach;
        source.GlobalPosition = at;
        source.PitchScale = _rng.RandfRange(.962f, 1.038f);
        source.Play();
    }

    private void Play(AudioStreamPlayer voice, float spread = .075f)
    {
        if (_muted || !IsNodeReady()) return;
        voice.PitchScale = _rng.RandfRange(1f - spread, 1f + spread);
        voice.Play();
    }

    private AudioStreamPlayer Next(AudioStreamPlayer[] sounds, ref int last)
    {
        int offset = _rng.RandiRange(1, last < 0 ? sounds.Length : sounds.Length - 1);
        last = (last + offset) % sounds.Length;
        return sounds[last];
    }

    public override void _Process(double delta)
    {
        UpdateAmbience((float)delta);
        _soilDelay -= delta;
        _callDelay -= delta;
        _birdDelay -= delta;
        if (_birdDelay > 0) return;
        var bird = Next(_birds, ref _lastBird);
        bird.VolumeDb = _rng.RandfRange(-26f, -20f);
        Play(bird, .13f);
        _birdDelay = _rng.RandfRange(8f, 23f);
    }

    private void StopCues()
    {
        foreach (var node in GetChildren())
            if (node is AudioStreamPlayer player && player != _ambience)
                player.Stop();
        foreach (var source in _spatial) source.Stop();
    }

    public void StopAll()
    {
        _muted=true;
        SetProcess(false);
        _ambience.Stop();
        StopCues();
    }

    public void Step(bool heavy) =>
        Play(heavy ? Next(_hoof, ref _lastHoof) : Next(_foot, ref _lastFoot), .11f);

    public void Place() => Play(_timber);
    public void RemovePiece() => Play(_salvage);
    public void Gate() => Play(_gate);

    public void Level()
    {
        if (_soilDelay > 0) return;
        Play(_soil, .12f);
        _soilDelay = .28;
    }

    public void Call()
    {
        if (_callDelay > 0) return;
        Play(_call, .08f);
        _callDelay = 2.6;
    }
}
