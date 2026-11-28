import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { cleanWords, generateWords, createWordServer } from './server.mjs';

const fallback = JSON.parse(await readFile(new URL('../Assets/Resources/TypingWordsFallback.json', import.meta.url))).words;
const mockResponse = words => ({ ok: true, json: async () => ({ status: 'completed', output: [
  { type: 'message', content: [{ type: 'output_text', text: JSON.stringify({ words }) }] }
] }) });

test('deduplicate normalized Korean words and reject over-six-character/unsafe values', () => {
  assert.deepEqual(cleanWords([' 논문 ', '논문', '교수연구실', '가나다라마바사', 'A학점', '<b>교수</b>', null, '가', '강의 계획서', '강의']),
    ['논문', '교수연구실', '강의']);
  assert.equal(cleanWords(fallback).length, fallback.length);
  assert.ok(fallback.length >= 100);
});

test('OpenAI request uses structured output, server key, bounded university prompt and six-character limit', async () => {
  let body;
  const words = await generateWords(2, { key: 'fake-test-key', fetchImpl: async (url, options) => {
    assert.equal(url, 'https://api.openai.com/v1/responses');
    assert.equal(options.headers.Authorization, 'Bearer fake-test-key');
    body = JSON.parse(options.body);
    return mockResponse(['교수', '강의']);
  } });
  assert.deepEqual(words, ['교수', '강의']);
  assert.equal(body.text.format.strict, true);
  assert.equal(body.store, false);
  assert.match(body.instructions, /2~6글자/);
  assert.match(body.instructions, /대학/);
});

test('incomplete, invalid, short and failed API responses are rejected', async () => {
  for (const response of [mockResponse(['논문', '논문']), { ok: false, status: 429 },
    { ok: true, json: async () => ({ status: 'incomplete' }) }]) {
    await assert.rejects(generateWords(2, { key: 'fake', fetchImpl: async () => response }));
  }
});

test('HTTP endpoint validates counts, caches results, limits new generation and never exposes the key', async t => {
  let calls = 0;
  const server = createWordServer({ key: 'fake-secret', fetchImpl: async () => { calls++; return mockResponse(fallback); } });
  server.listen(0, '127.0.0.1');
  await new Promise(resolve => server.once('listening', resolve));
  t.after(() => new Promise(resolve => server.close(resolve)));
  const url = `http://127.0.0.1:${server.address().port}/words`;
  const post = count => fetch(url, { method: 'POST', body: JSON.stringify({ count }) });
  assert.equal((await post(121)).status, 400);
  const result = await post(32);
  assert.equal(result.status, 200);
  const text = await result.text();
  assert.ok(!text.includes('fake-secret'));
  assert.equal(JSON.parse(text).words.length, 32);
  assert.equal((await post(32)).status, 200);
  assert.equal(calls, 1);
  assert.equal((await post(60)).status, 429);
});

test('missing key returns recoverable unavailable response', async t => {
  const server = createWordServer({ key: '' });
  server.listen(0, '127.0.0.1');
  await new Promise(resolve => server.once('listening', resolve));
  t.after(() => new Promise(resolve => server.close(resolve)));
  const response = await fetch(`http://127.0.0.1:${server.address().port}/words`, { method: 'POST', body: '{"count":32}' });
  assert.equal(response.status, 503);
});
