// Reuse formatters across route rows and overlay updates.
const decimalFormatter = new Intl.NumberFormat("en-US", {
  maximumFractionDigits: 2,
});
const integerFormatter = new Intl.NumberFormat("en-US", {
  maximumFractionDigits: 0,
});

export const formatNumber = (value: number) => decimalFormatter.format(value);
export const formatInteger = (value: number) => integerFormatter.format(value);
