import assert from 'node:assert/strict';
import test from 'node:test';
import { parseMoney } from '../src/utils.ts';

test('reads ordinary amounts and Brazilian grouping without changing the value', () => {
  for (const [input, expected] of [
    ['10', 10], ['10,5', 10.5], ['10.50', 10.5], [' 02,50 ', 2.5],
    ['1.234', 1234], ['12.345.678,90', 12345678.9], ['0,01', 0.01]
  ]) {
    assert.equal(parseMoney(input), expected, input);
  }
});

test('rejects malformed or imprecise monetary values', () => {
  for (const input of ['', '1e3', '0x10', '1 2', '1,234', '1.2.345', '1,23,45', '1.,50', '9.999.999.999.999.999,99']) {
    assert.ok(Number.isNaN(parseMoney(input)), input);
  }
});
