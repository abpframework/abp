import { escapeHtmlChars } from '@abp/ng.core';
import { ePropType } from '../enums/props.enum';

const textValueResolvers = new WeakSet<object>();
const localizableTextValueResolvers = new WeakSet<object>();

/**
 * Marks a value resolver created by the framework whose result is plain text,
 * so the table escapes it before rendering it as HTML.
 * The result of a localizable resolver is also localized by the table before it is escaped.
 */
export function markAsTextValueResolver<T extends object>(
  valueResolver: T,
  localizable = false,
): T {
  textValueResolvers.add(valueResolver);
  if (localizable) {
    localizableTextValueResolvers.add(valueResolver);
  }

  return valueResolver;
}

export function isTextValueResolver(valueResolver: unknown): boolean {
  return typeof valueResolver === 'function' && textValueResolvers.has(valueResolver);
}

export function isLocalizableTextValueResolver(valueResolver: unknown): boolean {
  return typeof valueResolver === 'function' && localizableTextValueResolvers.has(valueResolver);
}

/**
 * Localizes the whole value as a key of the given resource texts. The value is not parsed as
 * a localization key, since it may contain the resource separator (e.g. an IPv6 address).
 */
export function localizeTextValue<T>(value: T, texts?: Record<string, string>): T | string {
  if (!texts || (typeof value !== 'string' && typeof value !== 'number')) {
    return value;
  }

  const key = String(value);
  return Object.prototype.hasOwnProperty.call(texts, key) && texts[key] ? texts[key] : value;
}

/**
 * The values of the date properties are formatted by the date pipe before they are shown.
 */
export function isDatePropType(propType?: string): boolean {
  return (
    propType === ePropType.Date || propType === ePropType.DateTime || propType === ePropType.Time
  );
}

export function shouldLocalizeTextValue(valueResolver: unknown, propType?: string): boolean {
  return isLocalizableTextValueResolver(valueResolver) && !isDatePropType(propType);
}

/**
 * Converts the value to an HTML-escaped text, so non-string values (like arrays) are not rendered as HTML.
 */
export function toPlainText(value: unknown): string {
  return value === undefined || value === null ? '' : escapeHtmlChars(String(value));
}
