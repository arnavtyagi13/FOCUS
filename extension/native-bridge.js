const HOST = 'com.focus.study';
const CLIENT_VERSION = 7;
const REQUEST_TIMEOUT_MS = 10000;
const INITIAL_RETRY_MS = 250;
const MAX_RETRY_MS = 30000;

/** Native transport only. Session state and serialization belong to the worker. */
export function createNativeBridge({runtime, alarms, onUpdate}) {
  let port = null, reconnectTimer = null, retryDelay = INITIAL_RETRY_MS;
  const pending = new Map();

  function scheduleReconnect() {
    clearTimeout(reconnectTimer);
    reconnectTimer = setTimeout(connect, retryDelay);
    retryDelay = Math.min(retryDelay * 2, MAX_RETRY_MS);
    alarms.create('desktopReconnect', {delayInMinutes: .5});
  }

  function connect() {
    if (port) return;
    clearTimeout(reconnectTimer);
    reconnectTimer = null;
    try {
      const connection = runtime.connectNative(HOST);
      port = connection;
      let announced = false;

      connection.onMessage.addListener(update => {
        if (update.rpcId) {
          const request = pending.get(update.rpcId);
          if (request) {
            pending.delete(update.rpcId);
            clearTimeout(request.timer);
            request.resolve(update);
          }
          return;
        }
        retryDelay = INITIAL_RETRY_MS;
        const firstSnapshot = !announced;
        announced = true;
        Promise.resolve(onUpdate(update, firstSnapshot)).catch(console.error);
      });

      connection.onDisconnect.addListener(() => {
        const error = new Error(runtime.lastError?.message || 'Windows connection closed.');
        if (port !== connection) return;
        port = null;
        for (const request of pending.values()) {
          clearTimeout(request.timer);
          request.reject(error);
        }
        pending.clear();
        scheduleReconnect();
      });
      connection.postMessage({command: 'watch', clientVersion: CLIENT_VERSION});
    } catch {
      port = null;
      scheduleReconnect();
    }
  }

  async function request(command, data = {}) {
    let result;
    try {
      if (port) {
        result = await new Promise((resolve, reject) => {
          const rpcId = crypto.randomUUID();
          const timer = setTimeout(() => {
            pending.delete(rpcId);
            reject(new Error('Windows request timed out.'));
          }, REQUEST_TIMEOUT_MS);
          pending.set(rpcId, {resolve, reject, timer});
          // requestId belongs to the focus transaction; rpcId belongs to transport.
          try {port.postMessage({command, ...data, rpcId});}
          catch (error) {
            pending.delete(rpcId);
            clearTimeout(timer);
            reject(error);
          }
        });
      } else {
        result = await runtime.sendNativeMessage(HOST, {command, ...data});
      }
    } catch {
      throw new Error('Connecting to Focus… Keep the app open and try again in a moment. If it stays disconnected, use Connect browser.');
    }
    if (!result?.ok) throw new Error(result?.error || 'Windows helper did not respond.');
    return result;
  }

  return {connect, request};
}
