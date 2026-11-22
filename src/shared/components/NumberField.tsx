import type { LucideIcon } from "lucide-react";

interface NumberFieldProps {
  id: string;
  label: string;
  icon: LucideIcon;
  value: number;
  min: number;
  max?: number;
  step: number;
  unit: string;
  description: string;
  className?: string;
  onChange: (value: number) => void;
}

export function NumberField({
  id,
  label,
  icon: Icon,
  value,
  min,
  max,
  step,
  unit,
  description,
  className = "",
  onChange,
}: NumberFieldProps) {
  return (
    <div className={`input-field${className ? ` ${className}` : ""}`}>
      <label htmlFor={id}>
        <Icon size={14} /> {label}
      </label>
      <div>
        <input
          id={id}
          type="number"
          min={min}
          max={max}
          step={step}
          value={value}
          onChange={(event) => onChange(Number(event.target.value))}
        />
        <span>{unit}</span>
      </div>
      <small>{description}</small>
    </div>
  );
}
