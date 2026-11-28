import http from 'node:http';
import { pathToFileURL } from 'node:url';

export function cleanWords(words) {
  if (!Array.isArray(words)) return [];
  return [...new Set(words.filter(w => typeof w === 'string')
    .map(w => w.trim().normalize('NFC')).filter(w => /^[가-힣]{2,6}$/.test(w)))];
}

export async function generateWords(count, { key, model = 'gpt-4.1-mini', fetchImpl = fetch } = {}) {
  if (!key) throw new Error('API key is not configured');
  const response = await fetchImpl('https://api.openai.com/v1/responses', {
    method: 'POST',
    headers: { Authorization: `Bearer ${key}`, 'Content-Type': 'application/json' },
    signal: AbortSignal.timeout(22000),
    body: JSON.stringify({
      model, store: false, max_output_tokens: 3500,
      instructions: '한국 대학 졸업 테마 타자게임의 출제자다. 교수와 대학에서 실제 사용하는 한국어 명사만 제공한다. 강의, 전공, 교양, 학점, 논문, 연구, 과제, 학사행정, 졸업 분야를 고르게 섞는다. 모든 단어는 완성형 한글 2~6글자다. 띄어쓰기, 숫자, 영문, 기호, 욕설, 고유명사, 만들어낸 합성어, 문장, 중복은 금지한다. 길이 2~4글자를 중심으로 하고 5~6글자는 소수만 포함한다.',
      input: `서로 다른 대학 용어 ${count}개를 생성해.`,
      text: { format: { type: 'json_schema', name: 'university_words', strict: true,
        schema: { type: 'object', additionalProperties: false, required: ['words'],
          properties: { words: { type: 'array', items: { type: 'string' } } } } } }
    })
  });
  if (!response.ok) throw new Error(`OpenAI request failed (${response.status})`);
  const data = await response.json();
  if (data.status !== 'completed') throw new Error('OpenAI response was incomplete');
  const output = (data.output ?? []).flatMap(item => item.type === 'message' ? item.content ?? [] : [])
    .filter(item => item.type === 'output_text').map(item => item.text).join('');
  const words = cleanWords(JSON.parse(output).words);
  if (words.length < count) throw new Error('Not enough valid unique words');
  return words.slice(0, count);
}

export function createWordServer({ key = process.env.OPENAI_API_KEY, model = process.env.OPENAI_MODEL,
  fetchImpl = fetch } = {}) {
  let pending;
  let cached;
  let nextRequestAt = 0;
  return http.createServer(async (req, res) => {
    const send = (status, body) => {
      res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' });
      res.end(JSON.stringify(body));
    };
    if (req.url === '/health' && req.method === 'GET') return send(200, { ready: Boolean(key) });
    if (req.url !== '/words' || req.method !== 'POST') return send(404, { error: 'Not found' });
    if (!key) return send(503, { error: 'Word service is not configured' });
    let input;
    try {
      let body = '';
      for await (const chunk of req) {
        body += chunk;
        if (Buffer.byteLength(body) > 1024) return send(413, { error: 'Request too large' });
      }
      input = JSON.parse(body);
    } catch { return send(400, { error: 'Invalid JSON' }); }
    const count = input?.count;
    if (!Number.isInteger(count) || count < 1 || count > 120) return send(400, { error: 'Count must be 1..120' });
    // Only a bounded, fixed-purpose request reaches OpenAI. No client prompts or API keys.
    if (cached && cached.expires > Date.now() && cached.words.length >= count)
      return send(200, { words: cached.words.slice(0, count) });
    if (pending || Date.now() < nextRequestAt) return send(429, { error: 'Please retry later' });
    nextRequestAt = Date.now() + 30000;
    try {
      pending = generateWords(count, { key, model, fetchImpl });
      const words = await pending;
      cached = { words, expires: Date.now() + 60000 };
      send(200, { words });
    } catch (error) {
      console.warn('Word generation failed:', error.message);
      send(502, { error: 'Word generation unavailable' });
    } finally { pending = null; }
  });
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const port = Number(process.env.PORT || 8787);
  const host = process.env.HOST || '127.0.0.1';
  createWordServer().listen(port, host, () => console.log(`Word service listening on ${host}:${port}`));
}
