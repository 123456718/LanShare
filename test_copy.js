/**
 * 单元测试 copy 函数的降级逻辑。
 * 模拟三种环境:
 *   1. 有 clipboard API + secure context (localhost/WebView2)
 *   2. 无 clipboard,有 execCommand (手机 http://192.168.x.x 场景)
 *   3. 都没有 (报错)
 */

// 用一个显式的 env 对象模拟环境,避免 Node 里对 window 的特殊语义
function makeCopy(env, showToast) {
  return async function copy(s) {
    if (!s) return;
    let ok = false;
    try {
      if (env.navigator?.clipboard && env.window?.isSecureContext) {
        await env.navigator.clipboard.writeText(s);
        ok = true;
      }
    } catch (_) {}
    if (!ok) {
      try {
        const ta = env.document.createElement('textarea');
        ta.value = s;
        ta.setAttribute('readonly', '');
        ta.style.position = 'fixed';
        env.document.body.appendChild(ta);
        ta.focus(); ta.select();
        ok = env.document.execCommand('copy');
        env.document.body.removeChild(ta);
      } catch (_) { ok = false; }
    }
    showToast(ok ? '✓ 已复制' : '✕ 复制失败');
    return ok;
  };
}

async function test(name, buildEnv, expectOk, expectMsg) {
  const toasts = [];
  const env = buildEnv();
  const copy = makeCopy(env, (m) => toasts.push(m));
  const ok = await copy('hello lanshare');
  const pass = ok === expectOk && toasts[0] === expectMsg;
  console.log(`${pass ? '✓' : '✗'} ${name}: ok=${ok} msg="${toasts[0]}"`);
  return { pass, env };
}

function makeDom(execCmd) {
  return {
    createElement: () => ({
      value:'', setAttribute(){}, style:{},
      focus(){}, select(){}, setSelectionRange(){}
    }),
    body: { appendChild(){}, removeChild(){} },
    execCommand: () => execCmd
  };
}

(async () => {
  let all = true;
  let r;

  r = await test(
    '场景1: WebView2 (clipboard + secure)',
    () => {
      let called = null;
      return {
        _called: null,
        navigator: { clipboard: { writeText: async function(s){ this._called = s; } } },
        window: { isSecureContext: true },
        document: makeDom(false)
      };
    }, true, '✓ 已复制'
  );
  all &= r.pass;

  r = await test(
    '场景2: 手机 http (无 clipboard,execCommand=true)',
    () => ({
      navigator: {},
      window: { isSecureContext: false },
      document: makeDom(true)
    }), true, '✓ 已复制'
  );
  all &= r.pass;

  r = await test(
    '场景3: clipboard 抛错 → fallback 成功',
    () => ({
      navigator: { clipboard: { writeText: async () => { throw new Error('denied'); } } },
      window: { isSecureContext: true },
      document: makeDom(true)
    }), true, '✓ 已复制'
  );
  all &= r.pass;

  r = await test(
    '场景4: 全部失败',
    () => ({
      navigator: {},
      window: { isSecureContext: false },
      document: makeDom(false)
    }), false, '✕ 复制失败'
  );
  all &= r.pass;

  console.log(`\n${all ? '✅ 全部通过' : '❌ 有失败'}`);
  process.exit(all ? 0 : 1);
})();
