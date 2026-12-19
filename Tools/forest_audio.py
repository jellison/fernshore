"""Render the inland ambience with Python, NumPy and SciPy."""
from audio import OUT, RATE, band, rng, tau, timeline, write
import numpy as np


def forest():
    t = timeline(27.8)
    period = len(t) / RATE

    # Wind behind the trees. Whole cycles keep the modulation continuous
    # across the loop point. The lower bands are common to both ears.
    def breeze(delay):
        phase = tau * (t - delay) / period
        return (0.62 + 0.17 * np.cos(phase - 1.9)
                + 0.13 * np.sin(3 * phase) + 0.095 * np.cos(5 * phase + 0.33)
                + 0.067 * np.sin(8 * phase + 0.79))

    def leaf_rustle():
        return (0.75 * band(t, 610, 1580) + 0.52 * band(t, 1700, 3950)
                + 0.23 * band(t, 3950, 7480))

    wide = breeze(0)
    air = (0.32 + wide) * (0.17 * band(t, 85, 194) + 0.23 * band(t, 185, 435))
    boughs = band(t, 305, 880)
    canopy = leaf_rustle()
    tracks = []
    for delay in (-0.32, 0.32):
        wind = breeze(delay)
        leaves = (0.31 * canopy + 0.69 * leaf_rustle())
        flutter = 1 + 0.10 * band(t, 3, 12) + 0.04 * band(t, 20, 45)
        tracks.append(air + (0.27 + wind) * (0.19 * boughs + 0.22 * band(t, 230, 1160))
                      + (0.12 + 0.31 * wind**2) * flutter * leaves)

    # Nearby branches catch a gust at different moments. Wrap every envelope
    # so a branch can move naturally across the join between repetitions.
    for _ in range(28):
        center = rng.uniform(0, period)
        width = rng.uniform(0.10, 0.51)
        level = rng.uniform(0.06, 0.28)
        angle = rng.uniform(0.04, 1.53)
        elapsed = (t - center + period / 2) % period - period / 2
        env = np.exp(-0.5 * (elapsed / np.where(elapsed < 0, width * 0.34, width))**2)
        sound = (0.34 * band(t, 360, 1460) + 0.6 * band(t, 1750, 6900))
        sound *= level * env * (1 + 0.25 * band(t, 8, 28))
        tracks[0] += sound * np.cos(angle)
        tracks[1] += sound * np.sin(angle)

    (OUT / "Forest").mkdir(exist_ok=True)
    write("Forest/forest", np.column_stack(tracks), loop=True)


if __name__ == "__main__":
    forest()
