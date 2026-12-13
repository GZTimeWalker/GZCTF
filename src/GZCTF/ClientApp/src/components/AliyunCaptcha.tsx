import { Button, Text } from '@mantine/core'
import { mdiCheck, mdiShieldOutline } from '@mdi/js'
import { Icon } from '@mdi/react'
import { forwardRef, useEffect, useId, useImperativeHandle, useState } from 'react'
import { useTranslation } from 'react-i18next'
import type { CaptchaInstance } from '@Components/Captcha'
import { useLanguage } from '@Utils/I18n'
import type { AliyunCaptchaInfo } from '@Api'

interface AliyunInstance {
  destroyCaptcha?: () => void
  hide?: () => void
}

type InitAliyunCaptcha = (options: {
  SceneId: string
  mode: 'popup'
  element: string
  button: string
  language: string
  delayBeforeSuccess: boolean
  success: (param: string) => void
  fail: () => void
  onError: () => void
  getInstance: (instance: AliyunInstance) => void
}) => void | Promise<void>

declare global {
  interface Window {
    AliyunCaptchaConfig?: { region: string; prefix: string }
    initAliyunCaptcha?: InitAliyunCaptcha
  }
}

let sdk: Promise<InitAliyunCaptcha> | undefined

function dispose(instance: AliyunInstance) {
  if (instance.destroyCaptcha) instance.destroyCaptcha()
  else instance.hide?.()
}

function loadSdk(region: string, prefix: string, nonce?: string) {
  if (sdk) return sdk

  window.AliyunCaptchaConfig = { region, prefix }
  sdk = new Promise<InitAliyunCaptcha>((resolve, reject) => {
    const script = document.createElement('script')
    script.src = 'https://o.alicdn.com/captcha-frontend/aliyunCaptcha/AliyunCaptcha.js'
    if (nonce) script.nonce = nonce
    const failed = () => {
      script.remove()
      sdk = undefined
      reject(new Error('Failed to load Alibaba Cloud CAPTCHA'))
    }
    script.onload = () => (window.initAliyunCaptcha ? resolve(window.initAliyunCaptcha) : failed())
    script.onerror = failed
    document.head.appendChild(script)
  })
  return sdk
}

type Status = 'loading' | 'ready' | 'error' | { token: string }

export const AliyunCaptcha = forwardRef<CaptchaInstance, AliyunCaptchaInfo & { nonce?: string }>(
  ({ region, prefix, sceneId, nonce }, ref) => {
    const { t } = useTranslation()
    const { language, locale } = useLanguage()
    const [status, setStatus] = useState<Status>('loading')
    const [attempt, setAttempt] = useState(0)
    const id = `aliyun-${useId()}-${attempt}`
    const verified = typeof status === 'object'

    const reset = () => {
      setStatus('loading')
      setAttempt((value) => value + 1)
    }

    useImperativeHandle(ref, () => ({
      getToken: async () => (verified ? { valid: true, token: status.token } : { valid: false }),
      cleanUp: reset,
    }))

    useEffect(() => {
      if (!region || !prefix || !sceneId) return
      let active = true
      let instance: AliyunInstance | undefined
      let expiry: number | undefined
      const onError = () => {
        if (!active) return
        active = false
        window.clearTimeout(expiry)
        setStatus('error')
      }

      loadSdk(region, prefix, nonce)
        .then((init) => {
          if (!active) return
          setStatus('ready')
          const selector = `#${CSS.escape(id)}`
          return init({
            SceneId: sceneId,
            mode: 'popup',
            element: selector,
            button: `${selector}-button`,
            language: language === 'zh-TW' ? 'tw' : locale === 'zh' ? 'cn' : locale === 'id' ? 'in' : locale,
            delayBeforeSuccess: false,
            getInstance: (captcha) => {
              if (active) instance = captcha
              else dispose(captcha)
            },
            success: (param) => {
              if (!active) return
              if (!param) return onError()
              window.clearTimeout(expiry)
              setStatus({ token: param })
              // V3 verification parameters expire 90 seconds after the challenge.
              expiry = window.setTimeout(reset, 90_000)
            },
            fail: () => {
              if (!active) return
              window.clearTimeout(expiry)
              setStatus('ready')
            },
            onError,
          })
        })
        .catch(onError)

      return () => {
        active = false
        window.clearTimeout(expiry)
        if (instance) dispose(instance)
      }
    }, [region, prefix, sceneId, nonce, id, language, locale])

    if (!region || !prefix || !sceneId) return <Text c="red">{t('common.error.param_missing')}</Text>

    return (
      <div key={id}>
        <div id={id} />
        {status === 'error' ? (
          <Button key="retry" type="button" fullWidth color="red" variant="light" onClick={reset}>
            {t('account.label.captcha')}: {t('common.button.retry')}
          </Button>
        ) : (
          <Button
            id={`${id}-button`}
            type="button"
            fullWidth
            variant="light"
            loading={status === 'loading'}
            disabled={verified}
            bg={verified ? 'var(--mantine-color-green-light)' : undefined}
            c={
              verified ? 'color-mix(in srgb, var(--mantine-color-green-6) 60%, var(--mantine-color-bright))' : undefined
            }
            aria-live="polite"
            leftSection={<Icon path={verified ? mdiCheck : mdiShieldOutline} size={0.8} />}
          >
            {verified ? t('account.button.captcha_verified') : t('account.button.captcha_verify')}
          </Button>
        )}
      </div>
    )
  }
)
