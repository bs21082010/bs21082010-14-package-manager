#!/usr/bin/env python3
"""Tiny package manager: registry, install/remove, dependency resolution, lockfile."""
import json, os, shutil, sys, hashlib

class PackageManager:
    def __init__(self, root):
        self.root=root
        self.db_path=os.path.join(root,"db.json")
        self.pkg_dir=os.path.join(root,"packages")
        os.makedirs(self.pkg_dir, exist_ok=True)
        self.registry={}
        self.installed = self._load()
    def _load(self):
        if os.path.exists(self.db_path): return json.load(open(self.db_path))
        return {}
    def _save(self):
        json.dump(self.installed, open(self.db_path,'w'), indent=2, sort_keys=True)
    def add_registry(self, name, version, deps=None, files=None):
        deps=deps or []; files = files or {f"{name}.txt": f"{name} {version}\n"}
        self.registry[(name,version)] = {"name":name,"version":version,"deps":deps,"files":files}
    def resolve(self, name, version=None):
        # pick latest version if not specified
        candidates = [(n,v) for (n,v) in self.registry if n==name]
        if not candidates: raise KeyError(f"package not found: {name}")
        if version:
            if (name,version) not in self.registry: raise KeyError(f"{name}=={version} not found")
            chosen=(name,version)
        else:
            # naive "latest" by string
            chosen=sorted(candidates)[-1]
        meta=self.registry[chosen]
        plan=[]
        for dep in meta["deps"]:
            if isinstance(dep, str): depn, depv = dep, None
            else: depn, depv = dep
            plan.extend(self.resolve(depn, depv))
        plan.append(chosen)
        # dedupe preserve order
        seen=set(); out=[]
        for p in plan:
            if p not in seen: seen.add(p); out.append(p)
        return out
    def install(self, name, version=None):
        plan=self.resolve(name, version)
        actions=[]
        for (n,v) in plan:
            if n in self.installed and self.installed[n]["version"]==v:
                actions.append(f"already {n}=={v}")
                continue
            meta=self.registry[(n,v)]
            dest=os.path.join(self.pkg_dir,n)
            os.makedirs(dest, exist_ok=True)
            for fn, content in meta["files"].items():
                with open(os.path.join(dest,fn),"w") as f: f.write(content)
            self.installed[n]={"version":v, "deps":meta["deps"]}
            actions.append(f"installed {n}=={v}")
        self._save()
        return actions
    def remove(self, name):
        if name not in self.installed: return f"{name} not installed"
        # refuse if something depends on it
        dependents=[n for n,m in self.installed.items() if name in [d if isinstance(d,str) else d[0] for d in m.get('deps',[])]]
        if dependents: return f"cannot remove {name}, required by {dependents}"
        shutil.rmtree(os.path.join(self.pkg_dir,name), ignore_errors=True)
        del self.installed[name]; self._save()
        return f"removed {name}"
    def list(self):
        return dict(self.installed)

if __name__=='__main__':
    root="/tmp/opencode/toypkg"
    if os.path.exists(root): shutil.rmtree(root)
    pm=PackageManager(root)
    # registry
    pm.add_registry("libc","1.0",[])
    pm.add_registry("libmath","1.0",["libc"])
    pm.add_registry("hello","1.0",["libmath"])
    pm.add_registry("goodbye","1.0",["libc"])
    print("== install hello ==")
    for a in pm.install("hello"): print(" ",a)
    print("== installed =="); print(json.dumps(pm.list(), indent=2))
    print("== install goodbye ==")
    for a in pm.install("goodbye"): print(" ",a)
    print("== remove libc (should fail) =="); print(" ", pm.remove("libc"))
    print("== remove hello =="); print(" ", pm.remove("hello"))
    print("== remove libmath =="); print(" ", pm.remove("libmath"))
    print("== remove libc =="); print(" ", pm.remove("libc"))
    print("== final =="); print(json.dumps(pm.list(), indent=2))
    print("Package manager demo OK.")
