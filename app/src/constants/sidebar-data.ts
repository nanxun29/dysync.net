import { AudioLinesIcon, BellDotIcon, DatabaseIcon, HeartIcon, LayoutDashboardIcon, ListTodoIcon, ListVideoIcon, PaletteIcon, PictureInPicture2Icon, PlayCircleIcon, ScrollTextIcon, SettingsIcon, ShieldCheckIcon, UserIcon, WrenchIcon } from '@lucide/vue'

import type { NavGroup, NavItem } from '@/components/app-sidebar/types'

type SidebarLink = Extract<NavItem, { url: string }>

export const settingsNavItems: SidebarLink[] = [
  { title: '任务调度', url: '/settings?tab=schedule', icon: UserIcon },
  { title: '视频下载', url: '/settings?tab=download', icon: WrenchIcon },
  { title: '下载偏好', url: '/settings?tab=prefs', icon: PaletteIcon },
  { title: '文件命名', url: '/settings?tab=naming', icon: BellDotIcon },
  { title: '存储与通知', url: '/settings?tab=storage', icon: PictureInPicture2Icon },
]

export const navData: NavGroup[] = [
  {
    title: '概览',
    items: [
      { title: '数据看板', url: '/dashboard', icon: LayoutDashboardIcon },
      { title: '我的抖音', url: '/douyin', icon: PlayCircleIcon },
      { title: '同步记录', url: '/records', icon: ListVideoIcon },
      { title: '任务中心', url: '/tasks', icon: ListTodoIcon },
      { title: '音频导出', url: '/audio', icon: AudioLinesIcon },
    ],
  },
  {
    title: '管理',
    items: [
      { title: '关注列表', url: '/follows', icon: HeartIcon },
      { title: '抖音授权', url: '/cookies', icon: ShieldCheckIcon },
      { title: '系统配置', url: '/settings', icon: SettingsIcon },
      { title: '数据迁移', url: '/database', icon: DatabaseIcon },
      { title: '系统日志', url: '/logs', icon: ScrollTextIcon },
    ],
  },
]

export const otherPages: NavGroup[] = []
