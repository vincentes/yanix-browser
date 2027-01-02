"""Exercise the save boundary with private test files only."""
import json
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from profiles import Profiles,Conflict,validate,parallel_profile

def example(slot,day=1):
    return {f"Profile_{slot}_Week":1,f"Profile_{slot}_Weekday":day,f"Profile_{slot}_Money":10.5}

class Checkpoints(unittest.TestCase):
    def setUp(self):
        tmp=TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root=Path(tmp.name)
        self.store=Profiles(self.root)

    def records(self):
        return json.loads(Profiles(self.root).snapshot())['slots']

    def test_parallel_copy_is_independent(self):
        root=self.root/"Original"
        source=Profiles(root)
        before=source.write(1,"",example(1))
        (root/"Photos").mkdir()
        (root/"Photos/file-101.json").write_text("{}")
        (root/"file-3.json").symlink_to(root/"file-1.json")
        (root/"private").write_text("unrelated")
        with ThreadPoolExecutor(max_workers=3) as pool:
            copies=list(pool.map(parallel_profile,[root]*3))
        self.assertEqual(len(set(copies)),1)
        copy=copies[0]
        self.assertTrue((copy/"Photos/file-101.json").exists())
        self.assertFalse((copy/"file-3.json").exists())
        self.assertFalse((copy/"private").exists())
        source.write(1,before,example(1,2))
        Profiles(copy).write(1,before,example(1,3))
        self.assertEqual(Profiles(parallel_profile(root))._read(1)["values"],example(1,3))
        self.assertEqual(source._read(1)["values"],example(1,2))

    def test_options_are_separate(self):
        settings={'Profile_0_Sensitivity':4,'Profile_0_ToggleRun':1,'Profile_0_FPSIndex':2}
        self.store.write(0,"",settings)
        self.assertEqual(self.records()['0']['values'],settings)
        self.assertEqual(self.records()['1']['values'],{})
        for bad in [{'Profile_0_Week':2},{'Profile_0_FPSIndex':7},{'Profile_1_CameraPosition':1}]:
            with self.assertRaises(ValueError):validate(0,bad)

    def test_global_display_flags(self):
        flags={'Profile_0_CensorBlood':1,'Profile_0_CensorPanties':1,'Profile_0_BlurKillingAnims':0}
        self.store.write(0,"",flags)
        self.assertEqual(self.records()['0']['values'],flags)
        for key in flags:
            for invalid in (-1,2,'1',1.0,True):
                with self.assertRaises(ValueError):validate(0,{key:invalid})
        for local in ('CensorCorpses','CensorWeapons','HideKillingAnims'):
            with self.assertRaises(ValueError):validate(0,{'Profile_0_'+local:1})

    def test_global_checklist(self):
        from profiles import CHECKLIST_FLAGS
        settings={'Profile_0_ToggleRun':1,'Profile_0_TotalPlaytime':91}
        rev=self.store.write(0,"",settings)
        flags={'Profile_0_Checklist_'+name:1 for name in CHECKLIST_FLAGS}
        self.assertEqual(len(flags),48)
        counters={'Profile_0_Checklist_HeadsHunted':20}
        self.store.write(0,rev,{**settings,**flags,**counters})
        self.assertEqual(self.records()['0']['values'],{**settings,**flags,**counters})
        self.assertEqual(self.records()['1']['values'],{})
        for name,invalid in [('WeaponMaster',2),('HeadHunter',True),('HeadsHunted',-1),
                             ('HeadsHunted',2147483648),('HeadsHunted','7'),('Week',1)]:
            with self.assertRaises(ValueError):
                validate(0,{'Profile_0_Checklist_'+name:invalid})

    def test_read_replace_delete(self):
        before=self.store.write(1,"",example(1))
        classic=self.store.write(11,"",example(11))
        self.assertEqual(self.records()['1']['values'],example(1))
        with self.assertRaises(Conflict):self.store.write(1,"",example(1,3))
        after=self.store.write(1,before,example(1,2))
        self.assertNotEqual(before,after)
        self.assertEqual(self.records()['1']['values'],example(1,2))
        self.assertEqual(json.loads((self.root/'file-1.previous').read_bytes())['values'],example(1))
        self.store.write(1,after,{})
        records=self.records()
        self.assertEqual(records['1']['values'],{})
        self.assertEqual(records['11']['revision'],classic)
        self.assertEqual(records['11']['values'],example(11))

    def test_independent_clients(self):
        def attempt(day):
            try:
                Profiles(self.root).write(1,"",example(1,day))
                return day
            except Conflict:return None
        with ThreadPoolExecutor(max_workers=3) as pool: wins=list(filter(None,pool.map(attempt,(1,2,3))))
        self.assertEqual(len(wins),1)
        self.assertEqual(self.records()['1']['values'],example(1,wins[0]))

    def test_conversation_index(self):
        data=example(1)|{"Profile_1_TopicLearnedByStudent_Keys":",".join(str(i)for i in range(2500))}
        self.store.write(1,"",data)
        self.assertEqual(self.records()['1']['values'],data)

    def test_bad_inputs(self):
        for slot,data in [(4,{}),(1,example(11)),(11,example(1)),(1,example(1,12)),(1,{"Profile_1_":[]}),(1,example(1)|{'Profile_1_F':float('nan')})]:
            with self.assertRaises(ValueError):validate(slot,data)

    def test_damaged_file(self):
        (self.root/'file-1.json').write_bytes(b'{')
        self.assertTrue(self.records()['1']['error'])
        self.store.write(2,'',example(2))
        self.assertFalse(self.records()['2'].get('error',False))
        with self.assertRaises(ValueError):self.store.write(1,'',example(1))
        self.assertEqual((self.root/'file-1.json').read_bytes(),b'{')

if __name__=='__main__':
    unittest.main()
