import { createEnumValueResolver } from '../lib/utils/enum.util';
import {
  isDatePropType,
  isLocalizableTextValueResolver,
  isTextValueResolver,
  localizeTextValue,
  markAsTextValueResolver,
  shouldLocalizeTextValue,
  toPlainText,
} from '../lib/utils/text-value-resolver.util';

describe('Text Value Resolver Utils', () => {
  describe('#markAsTextValueResolver', () => {
    it('should mark a resolver as a text resolver that is not localizable by default', () => {
      const resolver = markAsTextValueResolver(() => null);

      expect(isTextValueResolver(resolver)).toBe(true);
      expect(isLocalizableTextValueResolver(resolver)).toBe(false);
    });

    it('should mark a resolver as a localizable text resolver', () => {
      const resolver = markAsTextValueResolver(() => null, true);

      expect(isTextValueResolver(resolver)).toBe(true);
      expect(isLocalizableTextValueResolver(resolver)).toBe(true);
    });

    it('should not localize the already localized enum values again', () => {
      const resolver = createEnumValueResolver('MyEnum', { transformed: {} } as any, 'foo');

      expect(isTextValueResolver(resolver)).toBe(true);
      expect(isLocalizableTextValueResolver(resolver)).toBe(false);
    });

    it('should not treat other resolvers as text resolvers', () => {
      expect(isTextValueResolver(() => null)).toBe(false);
      expect(isLocalizableTextValueResolver(() => null)).toBe(false);
    });
  });

  describe('#localizeTextValue', () => {
    const texts = { 'EmploymentStatus:Active': 'Active', '2001': 'Two thousand one' };

    it('should return the localized text of a value that is a key of the resource', () => {
      expect(localizeTextValue('EmploymentStatus:Active', texts)).toBe('Active');
    });

    it('should not parse a value that contains the resource separator', () => {
      expect(localizeTextValue('2001:db8::1', texts)).toBe('2001:db8::1');
    });

    it('should localize a number value', () => {
      expect(localizeTextValue(2001, texts)).toBe('Two thousand one');
    });

    it('should not use the inherited members of the resource texts', () => {
      expect(localizeTextValue('constructor', texts)).toBe('constructor');
      expect(localizeTextValue('toString', texts)).toBe('toString');
    });

    it('should return the value itself when it is not a key of the resource', () => {
      expect(localizeTextValue('<b>EU</b>', texts)).toBe('<b>EU</b>');
      expect(localizeTextValue('EmploymentStatus:Active', undefined)).toBe(
        'EmploymentStatus:Active',
      );
      expect(localizeTextValue(42, texts)).toBe(42);
      expect(localizeTextValue(undefined, texts)).toBeUndefined();
    });
  });

  describe('#shouldLocalizeTextValue', () => {
    it('should localize the values of a localizable resolver', () => {
      const resolver = markAsTextValueResolver(() => null, true);

      expect(shouldLocalizeTextValue(resolver, 'string')).toBe(true);
      expect(shouldLocalizeTextValue(resolver, 'number')).toBe(true);
    });

    it('should not localize the values of the date properties', () => {
      const resolver = markAsTextValueResolver(() => null, true);

      expect(shouldLocalizeTextValue(resolver, 'date')).toBe(false);
      expect(shouldLocalizeTextValue(resolver, 'datetime')).toBe(false);
      expect(shouldLocalizeTextValue(resolver, 'time')).toBe(false);
    });

    it('should not localize the values of the other resolvers', () => {
      expect(
        shouldLocalizeTextValue(
          markAsTextValueResolver(() => null),
          'string',
        ),
      ).toBe(false);
      expect(shouldLocalizeTextValue(() => null, 'string')).toBe(false);
    });
  });

  describe('#isDatePropType', () => {
    it('should return true for the date property types', () => {
      expect(isDatePropType('date')).toBe(true);
      expect(isDatePropType('datetime')).toBe(true);
      expect(isDatePropType('time')).toBe(true);
    });

    it('should return false for the other property types', () => {
      expect(isDatePropType('string')).toBe(false);
      expect(isDatePropType(undefined)).toBe(false);
    });
  });

  describe('#toPlainText', () => {
    it('should escape the HTML of the values', () => {
      expect(toPlainText('<b>EU</b>')).toBe('&lt;b&gt;EU&lt;/b&gt;');
      expect(toPlainText(['<strong>a</strong>', 'b'])).toBe('&lt;strong&gt;a&lt;/strong&gt;,b');
    });

    it('should convert the other values to text', () => {
      expect(toPlainText(2001)).toBe('2001');
      expect(toPlainText(0)).toBe('0');
      expect(toPlainText(undefined)).toBe('');
      expect(toPlainText(null)).toBe('');
    });
  });
});
