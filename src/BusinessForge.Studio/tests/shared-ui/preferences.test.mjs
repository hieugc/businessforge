import test from 'node:test';
import assert from 'node:assert/strict';
import {parsePreferences,resolveTheme} from '../../src/shared/preferences/preferences.ts';
import {translate,authErrorMessageKey} from '../../src/shared/preferences/messages.ts';
import {ApiError} from '../../src/shared/api/api-error.ts';

test('preference parser tolerates corrupt values and validates each setting', () => {
  assert.deepEqual(parsePreferences('{'),{locale:'vi',theme:'system'});
  assert.deepEqual(parsePreferences(null),{locale:'vi',theme:'system'});
  assert.deepEqual(parsePreferences('{"locale":"en","theme":"broken"}'),{locale:'en',theme:'system'});
  assert.deepEqual(parsePreferences('{"locale":"en","theme":"dark"}'),{locale:'en',theme:'dark'});
});

test('system follows OS and manual selection overrides it', () => {
  assert.equal(resolveTheme('system',true),'dark');
  assert.equal(resolveTheme('system',false),'light');
  assert.equal(resolveTheme('light',true),'light');
  assert.equal(resolveTheme('dark',false),'dark');
});

test('auth messages use distinct localized codes, not server text', () => {
  const failure = new ApiError(500,'internal-secret','INTERNAL_ERROR','login');
  const unavailable = new ApiError(503,'internal-secret','SERVICE_UNAVAILABLE','login');
  assert.equal(translate('en',authErrorMessageKey(failure)),'The service failed to process your sign-in. Please try again.');
  assert.equal(translate('vi',authErrorMessageKey(unavailable)),'Dịch vụ đăng nhập đang tạm ngừng. Vui lòng thử lại.');
  assert.equal(authErrorMessageKey(new ApiError(500,'secret','constructor')),'genericError');
});
