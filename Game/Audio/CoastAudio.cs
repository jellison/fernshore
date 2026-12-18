using Godot;

// Positional audio can be added when other players and tames enter the scene.
// These short, local cues intentionally never modify the shared Master bus.
public partial class CoastAudio : Node
{
    private readonly RandomNumberGenerator _rng = new();
    private readonly AudioStreamPlayer[] _foot = new AudioStreamPlayer[4];
    private readonly AudioStreamPlayer[] _hoof = new AudioStreamPlayer[3];
    private readonly AudioStreamPlayer[] _birds = new AudioStreamPlayer[3];
    private AudioStreamPlayer _water = null!;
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
            _water.VolumeDb = value ? -80f : SeaDb;
            if (!value) return;
            foreach (var node in GetChildren())
                if (node is AudioStreamPlayer player && player != _water)
                    player.Stop();
        }
    }

    private const float SeaDb = -11.5f;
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
        _water = Voice("shore", _muted ? -80f : SeaDb);
        var stream = (AudioStreamWav)_water.Stream;
        stream.LoopBegin = 0;
        stream.LoopEnd = Mathf.RoundToInt((float)stream.GetLength() * stream.MixRate);
        stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        _water.Play(_rng.RandfRange(0f, (float)stream.GetLength() * .85f));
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
        _soilDelay -= delta;
        _callDelay -= delta;
        _birdDelay -= delta;
        if (_birdDelay > 0) return;
        var bird = Next(_birds, ref _lastBird);
        bird.VolumeDb = _rng.RandfRange(-26f, -20f);
        Play(bird, .13f);
        _birdDelay = _rng.RandfRange(8f, 23f);
    }

    public void StopAll()
    {
        _muted=true;
        SetProcess(false);
        foreach (var node in GetChildren())
            if (node is AudioStreamPlayer player) player.Stop();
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
