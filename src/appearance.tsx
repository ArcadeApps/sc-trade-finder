import {
  DEFAULT_FONT_SCALE,
  MIN_FONT_SCALE,
  MAX_FONT_SCALE,
  fontGroups,
  normalizeFontScales,
  type FontScales,
} from "./appearance-settings";

export function AppearanceSettingsTab({
  scales,
  saved,
  onChange,
}: {
  scales: FontScales;
  saved: boolean;
  onChange: (value: FontScales) => void;
}) {
  return (
    <div>
      <h2>Appearance</h2>
      <p>
        Adjust text size for your monitor. Changes apply immediately throughout
        the companion and are saved on this device.
      </p>
      {fontGroups.map(({ id, label, description }) => (
        <div className="font-scale-control" key={id}>
          <label htmlFor={`font-scale-${id}`}>
            {label} · {scales[id]}%
          </label>
          <input
            id={`font-scale-${id}`}
            type="range"
            min={MIN_FONT_SCALE}
            max={MAX_FONT_SCALE}
            step="0.5"
            value={scales[id]}
            aria-valuetext={`${scales[id]}%`}
            aria-describedby={`font-scale-${id}-help`}
            onChange={(event) =>
              onChange({ ...scales, [id]: Number(event.target.value) })
            }
          />
          <div className="font-scale-limits" aria-hidden="true">
            <span>80%</span>
            <span>200%</span>
          </div>
          <p id={`font-scale-${id}-help`}>{description}</p>
          <button
            className="secondary"
            type="button"
            onClick={() => onChange({ ...scales, [id]: DEFAULT_FONT_SCALE })}
          >
            Reset {label.toLowerCase()}
          </button>
        </div>
      ))}
      <p>
        Default: {DEFAULT_FONT_SCALE}%. Use the arrow keys for 0.5% adjustments.
      </p>
      <button
        className="secondary"
        type="button"
        onClick={() => onChange(normalizeFontScales(null))}
      >
        Reset all text sizes
      </button>
      <p role="status">
        {saved
          ? "Text sizes saved on this device."
          : "Text sizes applied for this session, but could not be saved locally."}
      </p>
    </div>
  );
}
