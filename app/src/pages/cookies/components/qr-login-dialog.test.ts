// @vitest-environment happy-dom

import { flushPromises, mount } from '@vue/test-utils'
import { expect, it, vi } from 'vitest'

import { cookieApi } from '@/services/api/dysync'

import QrLoginDialog from './qr-login-dialog.vue'

vi.mock('@/components/ui/dialog', () => {
  const wrapper = { template: '<div><slot /></div>' }
  return {
    Dialog: wrapper,
    DialogContent: wrapper,
    DialogDescription: wrapper,
    DialogFooter: wrapper,
    DialogHeader: wrapper,
    DialogTitle: wrapper,
  }
})

vi.mock('@/services/api/dysync', () => ({
  cookieApi: {
    qrStart: vi.fn().mockResolvedValue({ id: 'test-session', state: 'scanned', showBrowser: true }),
    qrScreenshot: vi.fn().mockResolvedValue({ image: 'data:image/jpeg;base64,AA==' }),
    qrAction: vi.fn(),
    qrCancel: vi.fn().mockResolvedValue(undefined),
  },
}))

it('converts a touch on the scaled verification image to one click and displays a relay failure', async () => {
  vi.mocked(cookieApi.qrAction).mockRejectedValueOnce(new Error('操作未能发送到浏览器'))
  const dialog = mount(QrLoginDialog, { props: { open: true } })
  try {
    await flushPromises()
    const image = dialog.get('img[alt="扫码浏览器画面"]').element as HTMLImageElement
    Object.defineProperties(image, {
      naturalWidth: { value: 1280 },
      naturalHeight: { value: 900 },
      getBoundingClientRect: { value: () => new DOMRect(100, 50, 640, 450) },
      setPointerCapture: { value: () => { throw new Error('Pointer capture unavailable') } },
    })
    const touch = { pointerId: 7, pointerType: 'touch', button: 0, clientX: 420, clientY: 275 }
    image.dispatchEvent(new PointerEvent('pointerdown', touch))
    image.dispatchEvent(new PointerEvent('pointerup', touch))
    await flushPromises()

    expect(cookieApi.qrAction).toHaveBeenCalledTimes(1)
    expect(cookieApi.qrAction).toHaveBeenCalledWith('test-session', { type: 'click', x: 640, y: 450 })
    expect(dialog.get('[role="alert"]').text()).toContain('操作未能发送到浏览器')
  }
  finally {
    dialog.unmount()
  }
})
