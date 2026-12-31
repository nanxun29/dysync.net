// @vitest-environment happy-dom

import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'

import PaginationBar from '@/components/dysync/pagination-bar.vue'

describe('pagination-bar', () => {
  it('hides completely when totalPages <= 1', () => {
    const wrapper = mount(PaginationBar, {
      props: { page: 1, totalPages: 1, total: 3 },
    })
    expect(wrapper.find('nav').exists()).toBe(false)
  })

  it('renders navigation and emits update:page when totalPages > 1', async () => {
    const wrapper = mount(PaginationBar, {
      props: { page: 1, totalPages: 3, total: 45 },
    })
    expect(wrapper.find('nav').exists()).toBe(true)
    await wrapper.find('button[aria-label="下一页"]').trigger('click')
    expect(wrapper.emitted('update:page')?.[0]).toEqual([2])
  })
})
