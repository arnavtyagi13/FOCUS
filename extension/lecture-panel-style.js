// Solid surfaces avoid a continuously composited backdrop over the lecture.
export const PANEL_CSS = `
:host{all:initial;position:fixed;right:18px;top:50%;transform:translateY(-50%);z-index:2147483647;font:13px/1.5 'Segoe UI',system-ui,sans-serif;color:#e6cba5;color-scheme:dark}
:host([hidden]),[hidden]{display:none!important}
*{box-sizing:border-box}
button,input{font:inherit}button{cursor:pointer}
button:disabled{cursor:default;opacity:.5}
button:focus-visible,input:focus-visible,summary:focus-visible{outline:2px solid #dda052;outline-offset:3px}
svg{width:18px;height:18px;flex-shrink:0}
.chip{position:fixed;right:-18px;top:50%;transform:translateY(-50%);width:30px;height:112px;border:0;background:transparent;color:#e6cba5;display:grid;place-items:center}
.chip:before{content:'';height:60px;width:4px;border-radius:4px;background:#dda052}
.chip:hover,.chip:focus-visible{background:#534335;border-radius:8px 0 0 8px}
.handle-label{position:absolute;right:32px;white-space:nowrap;background:#40352d;border:1px solid #70573d;border-radius:7px;padding:8px 12px;opacity:0;pointer-events:none}
.chip:hover .handle-label,.chip:focus-visible .handle-label{opacity:1}
.card{width:320px;max-width:calc(100vw - 36px);max-height:calc(100dvh - 36px);overflow:auto;padding:20px;border:1px solid #70573d;border-radius:16px;background:#171b1e;box-shadow:0 12px 32px #0006;scrollbar-width:thin}
.top{display:flex;align-items:center;justify-content:space-between;margin-bottom:16px}
.brand{font-size:16px;font-weight:650;letter-spacing:.4px}.brand-mark{display:none}
.close{border:0;background:transparent;color:#c1b099;font-size:24px;line-height:1;width:36px;height:36px;border-radius:8px}
.close:hover{background:#534335}
h2{font-family:Georgia,'Times New Roman',serif;font-size:23px;line-height:1.25;margin:0;font-weight:600}h2 em{font-style:normal;color:#dda052}
.sub{color:#c1b099;margin:8px 0 16px}
.lecture{display:flex;gap:10px;padding:12px;background:#40352d;border-radius:10px;margin-bottom:18px}
.lecture-icon{color:#dda052;display:flex;align-items:center}.lecture-copy{min-width:0}
.detected,.source{font-size:12px;color:#c1b099}.detected{display:flex;align-items:center;gap:5px}
.detected svg{width:14px;height:14px}.title{font-weight:600;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;margin:4px 0}
.label{display:flex;align-items:center;gap:8px;font-weight:600;margin-bottom:8px}
.presets{display:grid;grid-template-columns:repeat(5,1fr);gap:5px;margin-bottom:16px}
.preset{padding:9px 0;border:1px solid #70573d;border-radius:7px;background:#40352d;color:#e6cba5;font-size:12px}
.preset[aria-pressed=true]{background:#dda052;color:#2f2117;border-color:#dda052}
.custom{display:flex;align-items:center;gap:8px;margin-bottom:16px;color:#c1b099;font-size:12px}
.custom input{width:75px;background:#40352d;color:#fff;border:1px solid #9a7957;border-radius:6px;padding:8px}
.levels{display:grid;grid-template-columns:repeat(3,1fr);gap:6px;margin-bottom:8px}
.level{position:relative;cursor:pointer;min-width:0}.level input{position:absolute;opacity:0;width:1px;height:1px}
.level span{display:block;padding:10px 6px;text-align:center;border:1px solid #70573d;border-radius:8px;background:#40352d}
.level input:checked+span{border-color:#dda052;background:#5d4730}.level input:focus-visible+span{outline:2px solid #dda052;outline-offset:3px}
.level svg,.level small{display:none}.level b{font-size:13px;font-weight:600}
.hint{font-size:12px;line-height:1.5;color:#c1b099;margin:10px 0}.policy{min-height:36px}
.start,.hide,.exit{display:flex;align-items:center;justify-content:center;gap:8px;width:100%;min-height:38px;border-radius:8px;padding:9px;border:1px solid #70573d}
.start{background:#dda052;color:#2f2117;border:0;font-weight:650}.start .arrow{display:none}
.hide{background:#534335;color:#e6cba5}.exit{background:transparent;color:#e5becb;margin-top:9px;border-color:#624550}
.timer-label{font-size:12px;color:#c1b099}.big-time{font-size:48px;line-height:1.2;font-weight:550;font-variant-numeric:tabular-nums;letter-spacing:-1px;margin:4px 0}
.state{font-size:12px;color:#c1b099;margin-bottom:12px}.state[data-state=playing]{color:#aed6c0}
.progress-row{margin:12px 0}.progress{width:100%;height:3px;appearance:none;border:0;border-radius:4px;overflow:hidden;background:#70573d}
.progress::-webkit-progress-bar{background:#70573d}.progress::-webkit-progress-value{background:#dda052}
.session-meta{display:flex;justify-content:space-between;color:#c1b099;font-size:12px;margin-bottom:10px}.session-meta svg{display:none}
.health{font-size:12px;color:#c9be9d;margin:8px 0 14px}.health[data-ok=true]{color:#aed6c0}
.confirm{width:100%;margin-top:10px;padding:9px;border:1px solid #8a6a81;border-radius:6px;background:#40352d;color:white}
.error{padding:10px;border-radius:7px;background:#3b2d2d;color:#f3c1b4;font-size:12px}
.recovery{border-top:1px solid #70573d;padding-top:12px;margin-top:14px}.recovery summary{cursor:pointer;color:#c1b099;font-size:12px}
@media(prefers-reduced-motion:no-preference){button{transition:background .12s}}
`;
